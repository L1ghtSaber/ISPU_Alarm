using ISPU_Alarm.AppCore.Interfaces.DTO;

namespace ISPU_Alarm.AppCore.Interfaces.Services;

public interface IScheduleImporter
{
    Task<ScheduleDownloadDto> DownloadScheduleAsync(string scheduleType, bool isTeacher, string target,
        IProgress<string>? progress = null, CancellationToken cancellationToken = default,
        Action<IReadOnlyList<string>>? onTypesRead = null);

    Task<ScheduleDownloadDto> DownloadAllAsync(IProgress<string> progress);
}
