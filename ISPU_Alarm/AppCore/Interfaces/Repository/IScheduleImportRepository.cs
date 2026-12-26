using ISPU_Alarm.AppCore.Interfaces.DTO;

namespace ISPU_Alarm.AppCore.Interfaces.Repository;

public delegate bool ShouldDisableObsoleteLesson(bool hasAlarm);

public interface IScheduleImportRepository
{
    Task<List<ScheduleDownloadDto>> GetDownloadsAsync(int semesterId);
    Task DeleteImportsAsync(IReadOnlyList<int> imports, CancellationToken token);
    Task RestoreAsync(int semesterId, IReadOnlyList<int> imports, ShouldDisableObsoleteLesson disable, CancellationToken token);
    Task SaveAsync(ScheduleImportDto import, ShouldDisableObsoleteLesson disableObsolete,
        CancellationToken cancellationToken);
}
