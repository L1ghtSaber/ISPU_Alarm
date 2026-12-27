using ISPU_Alarm.AppCore.Interfaces.DTO;

namespace ISPU_Alarm.AppCore.Interfaces.Services;

public interface IScheduleService
{
    Task<CalendarDto> GetCalendarAsync(DateOnly start, int days,
        SemesterDto? semester = null, IReadOnlyList<ScheduleDownloadDto>? sources = null,
        IReadOnlyList<ScheduleDownloadDto>? mine = null);
}
