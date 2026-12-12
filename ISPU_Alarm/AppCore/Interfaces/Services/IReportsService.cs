using ISPU_Alarm.AppCore.Interfaces.DTO;

namespace ISPU_Alarm.AppCore.Interfaces.Services;

public interface IReportsService
{
    Task<ReportDto> BuildReportAsync(short weekNumber = 1);
}
