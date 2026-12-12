using ISPU_Alarm.AppCore.Interfaces.DTO;
using ISPU_Alarm.AppCore.Interfaces.Repository;
using ISPU_Alarm.AppCore.Interfaces.Services;

namespace ISPU_Alarm.BLL.Services;

public class ReportsService : IReportsService
{
    private readonly IDbRepositoryFactory _dbFactory;

    public ReportsService(IDbRepositoryFactory dbFactory)
    {
        _dbFactory = dbFactory;
    }
    

    public async Task<ReportDto> BuildReportAsync(short weekNumber = 1)
    {
        await using var db = _dbFactory.Create();
        var dto = new ReportDto();

        var q = await db.Questionnaires.GetItemAsync(1);
        if (q is null || string.IsNullOrEmpty(q.Role))
            return dto;

        dto.Role = q.Role;
        dto.SleepMinutes = q.SleepMinutes;
        dto.TravelMinutes = q.TravelMinutes;
        dto.GetReadyMinutes = q.GetReadyMinutes;
        dto.ExtraBeforeLessonMinutes = q.ExtraBeforeLessonMinutes;

        int? unitId = null;
        int? teacherId = null;

        if (q.Role == "student")
        {
            unitId = q.AcademicUnitId ?? q.LastAcademicUnitId;
            if (!unitId.HasValue)
            {
                var units = await db.AcademicUnits.GetListAsync();
                unitId = units.OrderBy(u => u.FullName).FirstOrDefault()?.Id;
            }

            if (unitId.HasValue)
            {
                var u = await db.AcademicUnits.GetItemAsync(unitId.Value);
                dto.TargetDisplay = u?.Display;
            }
        }
        else
        {
            teacherId = q.TeacherId ?? q.LastTeacherId;
            if (!teacherId.HasValue)
            {
                var teachers = await db.Teachers.GetListAsync();
                teacherId = teachers.OrderBy(t => t.Name).FirstOrDefault()?.Id;
            }

            if (teacherId.HasValue)
            {
                var t = await db.Teachers.GetItemAsync(teacherId.Value);
                dto.TargetDisplay = t?.Name;
            }
        }

        if (!unitId.HasValue && !teacherId.HasValue)
            return dto;

        var lessons = await db.Lessons.GetLessonsAsync(unitId, teacherId, weekNumber);
        var timeslots = (await db.Timeslots.GetListAsync()).ToDictionary(t => t.Id);
        var weekDays = (await db.WeekDays.GetListAsync()).ToDictionary(w => w.Id);
        
        int TimeslotMinutes(short? id)
            => id.HasValue && timeslots.TryGetValue(id.Value, out var ts) 
                ? (int)(ts.EndTime - ts.StartTime).TotalMinutes : 0;

        // одна занятая пара считается один раз, даже если занятий несколько
        var sessions = lessons
            .GroupBy(l => new { l.WeekDayId, l.TimeslotId })
            .Select(g => (g.Key.WeekDayId, g.Key.TimeslotId))
            .ToList();

        dto.TotalLessons = sessions.Count;

        var loadByDay = new Dictionary<short, DayLoadDto>();
        foreach (var wd in weekDays.Values)
        {
            loadByDay[wd.Id] = new DayLoadDto
            {
                WeekDayId = wd.Id,
                WeekDayName = wd.Name,
                LessonCount = 0,
                BusyMinutes = 0
            };
        }

        foreach (var (weekDayId, timeslotId) in sessions)
        {
            if (!weekDayId.HasValue) continue;
            if (!loadByDay.TryGetValue(weekDayId.Value, out var day)) continue;

            day.LessonCount++;
            day.BusyMinutes += TimeslotMinutes(timeslotId);
        }

        dto.DaysLoad = loadByDay.Values.OrderBy(d => d.WeekDayId).ToList();

        int studyDays = dto.DaysLoad.Count > 0 ? dto.DaysLoad.Count : 6;
        dto.AverageLessonsPerDay = (double)dto.TotalLessons / studyDays;

        var busiest = dto.DaysLoad.OrderByDescending(d => d.LessonCount).FirstOrDefault();
        if (busiest is not null && busiest.LessonCount > 0)
        {
            dto.BusiestDayName = busiest.WeekDayName;
            dto.BusiestDayLessons = busiest.LessonCount;
        }

        int fixedDaily = (q.SleepMinutes ?? 0)
                         + (q.TravelMinutes ?? 0)
                         + (q.GetReadyMinutes ?? 0)
                         + (q.ExtraBeforeLessonMinutes ?? 0)
                         + (q.HomeworkIntervalMinutes ?? 0);
        int totalBusy = dto.DaysLoad.Sum(d => d.BusyMinutes);
        int avgBusy = totalBusy / studyDays;
        dto.FreeMinutesPerDay = Math.Max(0, 1440 - fixedDaily - avgBusy);

        return dto;
    }
}
