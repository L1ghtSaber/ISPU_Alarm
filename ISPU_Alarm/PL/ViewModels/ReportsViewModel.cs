using ISPU_Alarm.AppCore.Interfaces.DTO;
using ISPU_Alarm.AppCore.Interfaces.Services;

namespace ISPU_Alarm.PL.ViewModels;

public class ReportsViewModel
{
    private readonly IReportsService _service;

    public ReportDto? Report { get; private set; }

    public ReportsViewModel(IReportsService service)
    {
        _service = service;
    }

    public async Task LoadAsync(short weekNumber)
    {
        Report = await _service.BuildReportAsync(weekNumber);
    }
}
