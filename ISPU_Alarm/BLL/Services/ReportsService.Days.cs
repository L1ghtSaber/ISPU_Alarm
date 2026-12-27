using ISPU_Alarm.AppCore.DomainModel;
using ISPU_Alarm.AppCore.Enums;
using ISPU_Alarm.AppCore.Helpers;
using ISPU_Alarm.AppCore.Interfaces.DTO;
using ISPU_Alarm.AppCore.Interfaces.Errors;

namespace ISPU_Alarm.BLL.Services;

public partial class ReportsService
{
    private sealed class Day
    {
        internal readonly List<Interval> Lessons = [];
        internal readonly List<Interval> Personal = [];
        internal readonly List<Interval> Other = [];
        internal readonly HashSet<int> Slots = [];
        internal double Untimed;
    }

    private sealed class Frequency
    {
        private readonly Dictionary<string, int> _counts = new(StringComparer.OrdinalIgnoreCase);

        internal void Add(string? name)
        {
            if (string.IsNullOrWhiteSpace(name) || name.Trim() == "???") return;
            name = name.Trim();
            _counts[name] = _counts.GetValueOrDefault(name) + 1;
        }

        internal string? MostFrequent => _counts.OrderByDescending(x => x.Value)
            .ThenBy(x => x.Key, StringComparer.OrdinalIgnoreCase).Select(x => x.Key).FirstOrDefault();
    }

    private static void AddLessons(ReportDto report, Dictionary<DateOnly, Day> days,
        Dictionary<int, SemesterDto> semesters, List<ReportLessonDto> lessons, List<UserEvent> events,
        Dictionary<int, Timeslot> slots, CancellationToken token)
    {
        var changes = events.Where(e => e.Kind == EventKind.LESSON).ToDictionary(e => e.Id);
        var seen = new HashSet<(int, DateTime)>();
        var subjects = new Frequency();
        var participants = new Frequency();
        foreach (var row in lessons)
        {
            token.ThrowIfCancellationRequested();
            var slot = row.Slot;
            if (slot.IsContinuation || !semesters.TryGetValue(row.SemesterId, out var term)) continue;
            var first = term.StartsOn > report.From ? term.StartsOn : report.From;
            var last = term.EndsBefore <= report.Through ? term.EndsBefore.AddDays(-1) : report.Through;
            if (slot.Date is DateOnly once)
            {
                if (once < first || once > last) continue;
                first = last = once;
            }
            for (var date = first; date <= last; date = date.AddDays(1))
            {
                if (!AcademicCalendar.Includes(term, row.Period, slot, date)) continue;
                var midnight = date.ToDateTime(TimeOnly.MinValue);
                var start = midnight + slot.StartTime;
                if (!seen.Add((row.LessonId, start))) continue;
                if (changes.TryGetValue(row.LessonId, out var item))
                {
                    var change = PersonalCalendar.Change(item, start);
                    if (change.Replaced) { report.ReplacedLessons++; continue; }
                    if (change.Cancelled) { report.CancelledLessons++; continue; }
                }
                if (row.Replaced) report.ReplacedLessons++;
                if (slot.EndTime <= slot.StartTime || slot.Number is < 1 or > 7)
                    throw new AppErrorException(AppErrorCode.INVALID_LESSON_TIMES);
                var day = days[date];
                day.Slots.Add(slot.Number);
                day.Lessons.Add(new(start, midnight + slot.EndTime));
                for (int i = 1; i < slot.RowSpan && slot.Number + i <= 7; i++)
                {
                    if (!slots.TryGetValue(slot.Number + i, out var next))
                        throw new AppErrorException(AppErrorCode.INVALID_LESSON_TIMES);
                    day.Slots.Add(slot.Number + i);
                    day.Lessons.Add(new(midnight + next.StartTime, midnight + next.EndTime));
                }
                subjects.Add(row.Subject);
                foreach (var name in row.Participants.Distinct(StringComparer.OrdinalIgnoreCase))
                    participants.Add(name);
            }
        }
        report.MostFrequentSubject = subjects.MostFrequent;
        if (report.Role == "student") report.MostFrequentTeacher = participants.MostFrequent;
        else report.MostFrequentGroup = participants.MostFrequent;
    }

    private static void Split(Dictionary<DateOnly, Day> days, DateTime start, DateTime end, bool personal)
    {
        while (start < end)
        {
            var next = start.Date.AddDays(1);
            if (days.TryGetValue(DateOnly.FromDateTime(start), out var day))
                (personal ? day.Personal : day.Other).Add(new(start, end < next ? end : next));
            start = next;
        }
    }

    private static void AddPersonal(ReportDto report, Dictionary<DateOnly, Day> days, List<UserEvent> events,
        CancellationToken token)
    {
        var from = report.From.ToDateTime(TimeOnly.MinValue);
        var until = report.Through.AddDays(1).ToDateTime(TimeOnly.MinValue);
        var names = new Frequency();
        foreach (var item in events.Where(e => e.Kind == EventKind.PERSONAL))
        foreach (var occurrence in PersonalCalendar.Occurrences(item, from, until))
        {
            token.ThrowIfCancellationRequested();
            if (occurrence.Replaced || occurrence.Cancelled)
            {
                if (occurrence.Start < from) continue;
                if (occurrence.Replaced) report.ReplacedEvents++;
                else report.CancelledEvents++;
                continue;
            }
            names.Add(item.Title);
            Split(days, occurrence.Start, occurrence.End, true);
        }
        report.MostFrequentEvent = names.MostFrequent;
    }

    private static void AddDiary(ReportDto report, Dictionary<DateOnly, Day> days, List<Entry> entries,
        bool sleep, int? plan, TimeSpan? clock, CancellationToken token)
    {
        var stats = Diary(entries.Where(e => e.Day >= report.From && e.Day <= report.Through), plan, sleep);
        if (sleep) report.Sleep = stats;
        else report.Homework = stats;

        var recorded = new HashSet<DateOnly>();
        foreach (var entry in entries)
        {
            recorded.Add(entry.Day);
            if (entry.Start is DateTime a && entry.End is DateTime b)
                Split(days, a, b, false);
            else if (days.TryGetValue(entry.Day, out var day))
                day.Untimed += entry.Minutes;
        }

        // план заполняет пропуски только при оценке свободного времени
        if (plan is not > 0 || !clock.HasValue) return;
        var first = sleep ? report.From : report.From.AddDays(-1);
        var last = sleep ? report.Through.AddDays(1) : report.Through;
        for (var date = first; date <= last; date = date.AddDays(1))
        {
            token.ThrowIfCancellationRequested();
            if (recorded.Contains(date)) continue;
            var anchor = date.ToDateTime(TimeOnly.MinValue) + clock.Value;
            var start = sleep ? anchor.AddMinutes(-plan.Value) : anchor;
            Split(days, start, start.AddMinutes(plan.Value), false);
        }
    }

    internal static void CalculateDays(ReportDto report, Questionnaire q, Dictionary<int, SemesterDto> semesters,
        List<ReportLessonDto> lessons, List<UserEvent> events, Dictionary<int, Timeslot> slots,
        Dictionary<short, string> names, List<SleepRecordDto> sleep, List<HomeworkRecordDto> homework,
        CancellationToken token)
    {
        var days = new Dictionary<DateOnly, Day>();
        for (var date = report.From; date <= report.Through; date = date.AddDays(1))
        {
            token.ThrowIfCancellationRequested();
            days.Add(date, new());
        }
        AddLessons(report, days, semesters, lessons, events, slots, token);
        AddPersonal(report, days, events, token);
        AddDiary(report, days, sleep.Select(r => new Entry(r.Day, r.StartedAt, r.FinishedAt, r.DurationMinutes))
            .ToList(), true, q.SleepMinutes, q.WakeUpTime, token);
        AddDiary(report, days, homework.Select(r => new Entry(r.Day, r.StartedAt, r.FinishedAt, r.DurationMinutes))
            .ToList(), false, q.HomeworkIntervalMinutes, q.StartHomeworkTime, token);

        int advance = (q.GetReadyMinutes ?? 0) + (q.TravelMinutes ?? 0) + (q.ExtraBeforeLessonMinutes ?? 0);
        var starts = new List<double>();
        var ends = new List<double>();
        foreach (var (date, day) in days)
        {
            token.ThrowIfCancellationRequested();
            var midnight = date.ToDateTime(TimeOnly.MinValue);
            if (day.Lessons.Count > 0)
            {
                var first = day.Lessons.Min(i => i.Start);
                starts.Add((first - midnight).TotalMinutes);
                ends.Add((day.Lessons.Max(i => i.End) - midnight).TotalMinutes);
                if (advance > 0)
                    day.Other.Add(new(first.AddMinutes(-Math.Min(advance, (first - midnight).TotalMinutes)), first));
            }
            var weekday = (short)(((int)date.DayOfWeek + 6) % 7 + 1);
            var study = Minutes(day.Lessons);
            var scheduled = day.Lessons.Concat(day.Personal);
            var personal = Minutes(scheduled) - study;
            var busy = Minutes(scheduled.Concat(day.Other)) + day.Untimed;
            var load = new DayLoadDto
            {
                Date = date, WeekDayId = weekday, WeekDayName = names.GetValueOrDefault(weekday),
                LessonCount = day.Slots.Count, BusyMinutes = (int)Math.Round(study),
                PersonalMinutes = personal, FreeMinutes = Math.Max(0, 1440 - busy)
            };
            report.DaysLoad.Add(load);
            if (load.LessonCount > report.BusiestDayLessons)
            {
                report.BusiestDayLessons = load.LessonCount;
                report.BusiestLessonDate = date;
                report.BusiestDayName = load.WeekDayName;
            }
            if (personal > (report.BusiestPersonalDay?.Minutes ?? 0))
                report.BusiestPersonalDay = new(date, personal);
        }
        if (starts.Count > 0)
        {
            report.AverageFirstLesson = TimeSpan.FromMinutes(Math.Round(starts.Average()));
            report.AverageLastLessonEnd = TimeSpan.FromMinutes(Math.Round(ends.Average()));
        }
        report.TotalLessons = report.DaysLoad.Sum(d => d.LessonCount);
        report.AverageLessonsPerDay = (double)report.TotalLessons / report.DayCount;
        report.AverageLessonMinutes = report.DaysLoad.Average(d => d.BusyMinutes);
        report.AveragePersonalMinutes = report.DaysLoad.Average(d => d.PersonalMinutes);
        report.FreeMinutesPerDay = (int)Math.Round(report.DaysLoad.Average(d => d.FreeMinutes), MidpointRounding.AwayFromZero);
    }
}
