using ISPU_Alarm.AppCore.Interfaces.Errors;
using ISPU_Alarm.AppCore.DomainModel;
using ISPU_Alarm.AppCore.Interfaces.DTO;
using ISPU_Alarm.AppCore.Interfaces.Repository;
using ISPU_Alarm.AppCore.Interfaces.Services;

namespace ISPU_Alarm.BLL.Services;

public class ScheduleService : IScheduleService
{
    private readonly IDbRepositoryFactory _dbFactory;

    public ScheduleService(IDbRepositoryFactory dbFactory)
    {
        _dbFactory = dbFactory;
    }

    public async Task<CalendarDto> GetCalendarAsync(DateOnly start, int days,
        SemesterDto? semester = null, IReadOnlyList<ScheduleDownloadDto>? sources = null,
        IReadOnlyList<ScheduleDownloadDto>? mine = null)
    {
        if (days is not (3 or 7 or 14) || start.Year is < 2 or > 9998)
            throw new AppInputException(AppErrorCode.INVALID_SCHEDULE_PERIOD);
        await using var db = _dbFactory.Create();
        var slots = (await db.Timeslots.GetListAsync()).OrderBy(s => s.Id).ToList();
        if (slots.Count != 7 || slots.Where((s, i) => s.Id != i + 1 || s.EndTime <= s.StartTime ||
            (i > 0 && s.StartTime < slots[i - 1].EndTime)).Any())
            throw new AppErrorException(AppErrorCode.INVALID_LESSON_TIMES);
        var rows = new List<CalendarRowDto>();
        void Hour(int hour) => rows.Add(new(null, TimeSpan.FromHours(hour), TimeSpan.FromHours(hour + 1)));
        for (int hour = 4; hour < 8; hour++) Hour(hour);
        rows.AddRange(slots.Select(s => new CalendarRowDto(s.Id, s.StartTime, s.EndTime)));
        for (int hour = 21; hour < 28; hour++) Hour(hour);
        var from = start.ToDateTime(new TimeOnly(4, 0));
        var events = await db.ScheduleView.GetCalendarEventsAsync();
        var rules = await db.ScheduleView.GetAlarmRulesAsync();
        var pauses = rules.Count == 0 ? new List<EventPause>() : await db.ScheduleView.GetAlarmPausesAsync();
        return PersonalCalendar.Build(rows, events, rules, pauses, from, from.AddDays(days),
            semester, sources ?? [], mine ?? []);
    }
}
