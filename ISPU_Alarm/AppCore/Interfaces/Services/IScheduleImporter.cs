using ISPU_Alarm.AppCore.Interfaces.DTO;

namespace ISPU_Alarm.AppCore.Interfaces.Services;

public interface IScheduleImporter
{
    Task<List<string>> GetScheduleTypesAsync(CancellationToken cancellationToken = default);
    Task<ScheduleDownloadDto> DownloadScheduleAsync(string scheduleType, bool isTeacher, string target,
        IProgress<string>? progress = null, CancellationToken cancellationToken = default);

    Task<ScheduleDownloadDto> DownloadAllAsync(IProgress<string> progress);
}
