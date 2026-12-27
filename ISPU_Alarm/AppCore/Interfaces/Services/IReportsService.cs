using ISPU_Alarm.AppCore.Enums;
using ISPU_Alarm.AppCore.Interfaces.DTO;

namespace ISPU_Alarm.AppCore.Interfaces.Services;

public interface IReportsService
{
    Task<List<GameStatisticsDto>> GetGameStatisticsAsync();
    Task<List<AlarmStatisticsDto>> GetAlarmStatisticsAsync();
    Task<ReportDto> BuildReportAsync(ReportPeriod period, DateOnly? from = null, DateOnly? through = null,
        CancellationToken cancellationToken = default);
    Task<ReportDto> BuildReportAsync(short weekNumber = 1);
}
