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

    public async Task<DownloadSemestersDto> GetDownloadSemestersAsync()
    {
        await using var db = _dbFactory.Create();
        var state = await db.ScheduleView.GetAsync();
        var today = DateOnly.FromDateTime(DateTime.Today);
        var items = (await db.ScheduleView.GetSemestersAsync())
            .Select(s => SemesterCalendar.Describe(s, today)).ToList();
        return new(state.SemesterId, items.SingleOrDefault(x => x.CanDownload)?.Id, items);
    }

    public async Task SelectSemesterAsync(int? id)
    {
        await using var db = _dbFactory.Create();
        if (id.HasValue && !(await db.ScheduleView.GetSemestersAsync()).Any(s => s.Id == id))
            throw new ArgumentException("Семестр не найден.");
        await db.ScheduleView.SetSemesterAsync(id);
        await db.SaveAsync();
    }

    private async Task CheckSelectedSemesterAsync()
    {
        var state = await GetDownloadSemestersAsync();
        if (state.SelectedId.HasValue && state.SelectedId != state.CurrentId)
            throw new InvalidOperationException("Для загрузки выберите текущий семестр.");
    }

    public Task RestoreImportAsync(int semesterId, int importId, CancellationToken token = default)
        => _imports.RestoreAsync(semesterId, [importId], ScheduleImportPolicy.DisableObsolete, token);

    public Task DeleteImportsAsync(IReadOnlyList<int> imports, CancellationToken token = default)
        => _imports.DeleteImportsAsync(imports, token);

    public async Task<int> RestoreAsync(string scheduleType, bool isTeacher, string target,
        CancellationToken token = default)
    {
        token.ThrowIfCancellationRequested();
        if (string.IsNullOrWhiteSpace(scheduleType)) throw new ArgumentException("Укажите тип расписания.");
        var name = QuestionnaireTargetNormalizer.Normalize(target, !isTeacher);
        var state = await GetDownloadSemestersAsync();
        if ((state.SelectedId ?? state.CurrentId) is not int semester) return 0;
        var matches = (await GetHistoryAsync()).Where(h => h.IsActive && h.SemesterId == semester &&
            h.Role == (isTeacher ? "teacher" : "student") &&
            string.Equals(h.ScheduleType, scheduleType.Trim(), StringComparison.OrdinalIgnoreCase) &&
            h.MatchesTarget(name)).ToList();
        if (matches.Count == 0) return 0;
        if (matches.Count > 1 && name != QuestionnaireTargetNormalizer.EmptyTarget &&
            (isTeacher || string.IsNullOrEmpty(matches[0].ExternalId) ||
             matches.Any(h => h.ExternalId != matches[0].ExternalId) ||
             matches.Select(h => h.Target).Distinct().Count() != matches.Count))
            throw new InvalidOperationException("Найдено несколько одноимённых расписаний. Уточните подгруппу или выберите «–» для всех.");
        await _imports.RestoreAsync(semester, matches.Select(x => x.Id).ToList(), ScheduleImportPolicy.DisableObsolete, token);
        return matches.Count;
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
            throw new InvalidOperationException("Нет занятий с пригодными данными для сохранения.");
        if (summary.IsPartial && !acceptPartial)
            throw new InvalidOperationException("Подтвердите сохранение неполного расписания.");
        await CheckSelectedSemesterAsync();
        var plan = new ScheduleImportDto(download.ScheduleType.Trim(), download.IsTeacher, summary.IsPartial, pages);
        await _imports.SaveAsync(plan, ScheduleImportPolicy.DisableObsolete, cancellationToken);
    }

    public async Task<List<ScheduleDownloadDto>> GetDownloadsAsync()
    {
        await using var db = _dbFactory.Create();
        if (await SemesterCalendar.SelectedAsync(db.ScheduleView) is not int semester) return [];
        return await _imports.GetDownloadsAsync(semester);
    }

    public async Task<ScheduleDownloadDto> DownloadScheduleAsync(string scheduleType, bool isTeacher, string target,
        IProgress<string>? progress = null, CancellationToken cancellationToken = default,
        Action<IReadOnlyList<string>>? onTypesRead = null)
    {
        if (string.IsNullOrWhiteSpace(scheduleType))
            throw new ArgumentException("Укажите тип расписания.", nameof(scheduleType));
        var normalized = QuestionnaireTargetNormalizer.Normalize(target, !isTeacher);
        cancellationToken.ThrowIfCancellationRequested();
        await CheckSelectedSemesterAsync();
        cancellationToken.ThrowIfCancellationRequested();
        return await _importer.DownloadScheduleAsync(scheduleType.Trim(), isTeacher, normalized, progress, cancellationToken, onTypesRead);
    }
}
