using ISPU_Alarm.AppCore.Interfaces.DTO;

namespace ISPU_Alarm.AppCore.Interfaces.Services;

public interface IScheduleDownloadService
{
    Task<DownloadSemestersDto> GetDownloadSemestersAsync();
    Task SelectSemesterAsync(int? id);
    Task RestoreImportAsync(int semesterId, int importId, CancellationToken token = default);
    Task DeleteImportsAsync(IReadOnlyList<int> imports, CancellationToken token = default);
    Task<int> RestoreAsync(string scheduleType, bool isTeacher, string target, CancellationToken token = default);
    Task<List<ScheduleHistoryDto>> GetHistoryAsync();

    ImportSummaryDto InspectDownload(ScheduleDownloadDto download);
    Task SaveDownloadAsync(ScheduleDownloadDto download, bool acceptPartial = false, CancellationToken cancellationToken = default);
    Task<List<ScheduleDownloadDto>> GetDownloadsAsync();
    Task<ScheduleDownloadDto> DownloadScheduleAsync(string scheduleType, bool isTeacher, string target,
        IProgress<string>? progress = null, CancellationToken cancellationToken = default,
        Action<IReadOnlyList<string>>? onTypesRead = null);

    Task<ScheduleDownloadDto> DownloadAllAsync(IProgress<string> progress);
}
