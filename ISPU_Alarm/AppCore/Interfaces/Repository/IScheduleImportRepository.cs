using ISPU_Alarm.AppCore.Interfaces.DTO;

namespace ISPU_Alarm.AppCore.Interfaces.Repository;

public delegate bool ShouldDisableObsoleteLesson(bool hasAlarm);

public interface IScheduleImportRepository
{
    Task<List<ScheduleDownloadDto>> GetDownloadsAsync();
    Task SaveAsync(ScheduleImportDto import, ShouldDisableObsoleteLesson disableObsolete,
        CancellationToken cancellationToken);
}
