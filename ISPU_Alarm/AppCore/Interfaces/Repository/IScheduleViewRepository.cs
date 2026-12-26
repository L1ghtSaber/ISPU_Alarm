using ISPU_Alarm.AppCore.DomainModel;
using ISPU_Alarm.AppCore.Interfaces.DTO;

namespace ISPU_Alarm.AppCore.Interfaces.Repository;

public interface IScheduleViewRepository
{
    Task<List<UserEvent>> GetCalendarEventsAsync();
    Task<List<AlarmRuleDto>> GetAlarmRulesAsync();
    Task<List<EventPause>> GetAlarmPausesAsync();
    Task<ScheduleViewDto> GetAsync();
    Task SetSemesterAsync(int? id);
    Task SetLastOwnerAsync(int? academicUnitId, int? teacherId);
    Task<List<Semester>> GetSemestersAsync();
    Task<List<ScheduleHistoryDto>> GetHistoryAsync();
}
