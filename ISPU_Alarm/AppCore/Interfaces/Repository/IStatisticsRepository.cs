using ISPU_Alarm.AppCore.Interfaces.DTO;

namespace ISPU_Alarm.AppCore.Interfaces.Repository;

public interface IStatisticsRepository
{
    Task<List<GameStatisticsDto>> GetGameStatisticsAsync();
    Task<List<AlarmStatisticsDto>> GetAlarmStatisticsAsync();
}
