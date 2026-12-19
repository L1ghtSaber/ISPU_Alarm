using ISPU_Alarm.AppCore.Helpers;
using ISPU_Alarm.AppCore.Interfaces.DTO;
using ISPU_Alarm.AppCore.Interfaces.Repository;
using ISPU_Alarm.AppCore.Interfaces.Services;

namespace ISPU_Alarm.BLL.Services;

public class ScheduleDownloadService : IScheduleDownloadService
{
    private readonly IDbRepositoryFactory _dbFactory;
    private readonly IScheduleImporter _importer;

    private readonly IScheduleImportRepository _imports;

    public ScheduleDownloadService(IDbRepositoryFactory dbFactory, IScheduleImporter importer,
        IScheduleImportRepository imports)
    {
        _dbFactory = dbFactory;
        _importer = importer;
        _imports = imports;
    }

    public async Task<List<ScheduleHistoryDto>> GetHistoryAsync()
    {
        await using var db = _dbFactory.Create();
        return await db.ScheduleView.GetHistoryAsync();
    }

    private async Task CheckSelectedSemesterAsync(IReadOnlyList<ImportPageDto>? pages = null)
    {
        await using var db = _dbFactory.Create();
        var state = await db.ScheduleView.GetAsync();
        if (state.SemesterId is not int id) return;
        var semesters = await db.ScheduleView.GetSemestersAsync();
        var selected = semesters.SingleOrDefault(s => s.Id == id);
        if (selected == null || !SemesterCalendar.Describe(selected, DateOnly.FromDateTime(DateTime.Today)).CanDownload)
            throw new InvalidOperationException("Загрузка доступна только для текущего семестра.");
        if (pages != null && pages.Any(p => p.Term != selected.Term || p.StartYear != selected.StartYear))
            throw new InvalidOperationException("Период расписания не соответствует выбранному семестру.");
    }

    public async Task<ScheduleDownloadDto> DownloadAllAsync(IProgress<string> progress)
    {
        await CheckSelectedSemesterAsync();
        return await _importer.DownloadAllAsync(progress);
    }

    public ImportSummaryDto InspectDownload(ScheduleDownloadDto download)
        => ScheduleImportPolicy.Prepare(download, DateOnly.FromDateTime(DateTime.Today)).Summary;

    public async Task SaveDownloadAsync(ScheduleDownloadDto download, bool acceptPartial = false,
        CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        var (summary, pages) = ScheduleImportPolicy.Prepare(download, DateOnly.FromDateTime(DateTime.Today));
        if (summary.LessonCount == 0)
            throw new InvalidOperationException("Нет распознанных занятий для сохранения.");
        if (summary.IsPartial && !acceptPartial)
            throw new InvalidOperationException("Подтвердите сохранение неполного расписания.");
        await CheckSelectedSemesterAsync(pages);
        var plan = new ScheduleImportDto(download.ScheduleType.Trim(), download.IsTeacher, summary.IsPartial, pages);
        await _imports.SaveAsync(plan, ScheduleImportPolicy.DisableObsolete, cancellationToken);
    }

    public Task<List<ScheduleDownloadDto>> GetDownloadsAsync() => _imports.GetDownloadsAsync();

    public Task<List<string>> GetScheduleTypesAsync(CancellationToken cancellationToken = default)
        => _importer.GetScheduleTypesAsync(cancellationToken);

    public async Task<ScheduleDownloadDto> DownloadScheduleAsync(string scheduleType, bool isTeacher, string target,
        IProgress<string>? progress = null, CancellationToken cancellationToken = default)
    {
        if (string.IsNullOrWhiteSpace(scheduleType))
            throw new ArgumentException("Укажите тип расписания.", nameof(scheduleType));
        var normalized = QuestionnaireTargetNormalizer.Normalize(target, !isTeacher);
        cancellationToken.ThrowIfCancellationRequested();
        await CheckSelectedSemesterAsync();
        cancellationToken.ThrowIfCancellationRequested();
        return await _importer.DownloadScheduleAsync(scheduleType.Trim(), isTeacher, normalized, progress, cancellationToken);
    }
}
