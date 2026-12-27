using ISPU_Alarm.AppCore.DomainModel;
using ISPU_Alarm.AppCore.Enums;
using ISPU_Alarm.AppCore.Interfaces.DTO;
using ISPU_Alarm.AppCore.Interfaces.Errors;
using ISPU_Alarm.AppCore.Interfaces.Repository;

namespace ISPU_Alarm.BLL.Services;

public partial class ReportsService
{
    public Task<ReportDto> BuildReportAsync(ReportPeriod period, DateOnly? from = null, DateOnly? through = null,
        CancellationToken cancellationToken = default)
    {
        var today = DateOnly.FromDateTime(DateTime.Today);
        var range = Dates(period, today, from, through);
        return Task.Run(() => BuildAsync(period, today, range.From, range.Through, cancellationToken), cancellationToken);
    }

    internal static (DateOnly From, DateOnly Through) Dates(ReportPeriod period, DateOnly today,
        DateOnly? from = null, DateOnly? through = null)
    {
        if (period == ReportPeriod.CUSTOM)
        {
            if (from is not DateOnly a || through is not DateOnly b || a > b || a.Year < 2 || b.Year > 9998)
                throw new AppInputException(AppErrorCode.INVALID_PERIOD_BOUNDS);
            return (a, b);
        }
        if (period == ReportPeriod.SEMESTER)
        {
            var (year, term) = SemesterCalendar.Identify(today);
            var semester = SemesterCalendar.Describe(new() { StartYear = year, Term = term }, today);
            if (!semester.CanDownload) throw new AppInputException(AppErrorCode.NO_CURRENT_SEMESTER);
            return (semester.StartsOn, today);
        }
        return period switch
        {
            ReportPeriod.TODAY => (today, today),
            ReportPeriod.WEEK => (today.AddDays(-6), today),
            ReportPeriod.TWO_WEEKS => (today.AddDays(-13), today),
            ReportPeriod.MONTH => (today.AddDays(1).AddMonths(-1), today),
            _ => throw new AppInputException(AppErrorCode.INVALID_PERIOD)
        };
    }

    private static async Task<(LessonOwnerDto Owner, string Name)> OwnerAsync(IDbRepository db, Questionnaire q)
    {
        if (q.Role == "student" && q.AcademicUnitId is int unitId)
        {
            var unit = await db.AcademicUnits.GetItemAsync(unitId);
            if (unit == null || string.IsNullOrWhiteSpace(unit.SubNumber))
                throw new AppInputException(AppErrorCode.INVALID_SUBGROUP);
            return (new(unitId, null), unit.Display);
        }
        if (q.Role == "teacher" && q.TeacherId is int teacherId)
        {
            var teacher = await db.Teachers.GetItemAsync(teacherId);
            if (teacher == null) throw new AppInputException(AppErrorCode.TEACHER_ID_NOT_FOUND);
            return (new(null, teacherId), teacher.Name);
        }
        throw new AppInputException(AppErrorCode.GROUP_OR_TEACHER_REQUIRED);
    }

    private async Task<ReportDto> BuildAsync(ReportPeriod period, DateOnly today, DateOnly from, DateOnly through,
        CancellationToken token)
    {
        await using var db = _dbFactory.Create();
        var q = await db.Questionnaires.GetItemAsync(1);
        if (q == null || q.Role is not ("student" or "teacher"))
            throw new AppInputException(AppErrorCode.ROLE_REQUIRED);
        var (owner, name) = await OwnerAsync(db, q);
        var report = new ReportDto
        {
            Period = period, From = from, Through = through, Role = q.Role, TargetDisplay = name,
            SleepMinutes = q.SleepMinutes, TravelMinutes = q.TravelMinutes, GetReadyMinutes = q.GetReadyMinutes,
            ExtraBeforeLessonMinutes = q.ExtraBeforeLessonMinutes
        };
        token.ThrowIfCancellationRequested();
        var semesters = (await db.ScheduleView.GetSemestersAsync()).Select(s => SemesterCalendar.Describe(s, today))
            .Where(s => s.StartsOn <= through && s.EndsBefore > from).ToDictionary(s => s.Id);
        var lessons = await db.Statistics.GetReportLessonsAsync(owner, semesters.Keys.ToArray(), token);
        var events = await db.ScheduleView.GetCalendarEventsAsync();
        var slots = (await db.Timeslots.GetListAsync()).ToDictionary(t => (int)t.Id);
        var names = (await db.WeekDays.GetListAsync()).ToDictionary(d => d.Id, d => d.Name);

        // для занятости нужны также части соседних записей, попавшие в границы отчёта
        var sleep = await db.Statistics.GetSleepAsync(from, through.AddDays(1), token);
        var homework = await db.Statistics.GetHomeworkAsync(from.AddDays(-1), through, token);
        
        var rules = await db.ScheduleView.GetAlarmRulesAsync();
        var pauses = await db.ScheduleView.GetAlarmPausesAsync();

        var planned = PlannedAlarms(events, rules, pauses, semesters,
            lessons, from, through, q.Role == "teacher", name, token);
        
        report.Games = await db.Statistics.GetGameStatisticsAsync(from, through, token);
        report.Alarms = Alarms(await db.Statistics.GetSessionsAsync(from, through, token), planned, rules, report.DayCount);
        CalculateDays(report, q, semesters, lessons, events, slots, names, sleep, homework, token);
        return report;
    }
    
    private static List<AlarmOccurrenceDto> PlannedAlarms(
    List<UserEvent> events, List<AlarmRuleDto> rules, List<EventPause> pauses,
    Dictionary<int, SemesterDto> semesters, List<ReportLessonDto> lessons,
    DateOnly from, DateOnly through, bool teacher, string name,
    CancellationToken token)
{
    if (rules.Count == 0) return [];

    var byId = events.ToDictionary(e => e.Id);
    var start = from.ToDateTime(TimeOnly.MinValue);
    var end = through.AddDays(1).ToDateTime(TimeOnly.MinValue);

    // будильники, не зависящие от расписания занятий
    bool LinkedToLesson(AlarmRuleDto rule) =>
        rule.Mode == "first_lesson" ||
        rule.Mode == "event" && rule.AnchorEventId is int id &&
        (!byId.TryGetValue(id, out var item) || item.Kind == EventKind.LESSON);

    var independent = rules.Where(r => !LinkedToLesson(r)).ToList();
    var linked = rules.Where(LinkedToLesson).ToList();

    var planned = PersonalCalendar.GetAlarms(
        byId, independent, pauses, start, end, null, [], []);

    if (linked.Count == 0) return planned;

    var owner = new ScheduleOwnerDto(name, "", null, null);

    foreach (var group in lessons.GroupBy(l => l.SemesterId))
    {
        token.ThrowIfCancellationRequested();

        if (!semesters.TryGetValue(group.Key, out var semester)) continue;

        var pages = group.GroupBy(l => l.Period)
            .Select(g => new ScheduleDownloadPageDto(owner,
                g.Select(l => l.Slot with
                {
                    Lessons =
                    [
                        new ScheduleLessonDto(l.Subject ?? "", NormLessonType.OTHER,
                            "", [], [], "", "", "", true)
                        {
                            LessonId = l.LessonId
                        }
                    ]
                }).ToList(), null)
            {
                Period = g.Key
            }).ToList();

        List<ScheduleDownloadDto> sources =
        [
            new ScheduleDownloadDto("", teacher, name, pages)
        ];

        planned.AddRange(PersonalCalendar.GetAlarms(
            byId, linked, pauses, start, end, semester,
            sources, sources, forReport: true));
    }

    return planned.DistinctBy(a => (a.Id, a.Start))
        .OrderBy(a => a.Start).ToList();
}
}
