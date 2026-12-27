using ISPU_Alarm.AppCore.Interfaces.Errors;
using ISPU_Alarm.PL.Helpers;
using ISPU_Alarm.Resources.Strings;
using System.ComponentModel;
using System.Runtime.CompilerServices;
using System.Windows.Input;
using ISPU_Alarm.AppCore.Helpers;
using ISPU_Alarm.AppCore.Interfaces.DTO;
using ISPU_Alarm.AppCore.Interfaces.Services;
using ISPU_Alarm.PL.Interfaces;

namespace ISPU_Alarm.PL.ViewModels;

public sealed class DownloadViewModel : INotifyPropertyChanged
{
    internal readonly record struct SemesterOption(int? Id, string Text, bool Selected);

    private readonly string _semesterFormat = ScheduleDownload.SemesterFormat;
    private readonly string _firstTerm = ScheduleDownload.FirstTerm;
    private readonly string _secondTerm = ScheduleDownload.SecondTerm;
    private readonly ActionCommand _restore;
    private DownloadSemestersDto _semesters = new(null, null, []);
    private List<ScheduleHistoryDto> _history = [];
    internal int? EffectiveId => _semesters.SelectedId ?? _semesters.CurrentId;
    private IEnumerable<ScheduleHistoryDto> SemesterHistory =>
        _history.Where(h => h.IsActive && EffectiveId.HasValue && h.SemesterId == EffectiveId);
    private IEnumerable<ScheduleHistoryDto> TypeHistory => SemesterHistory.Where(h =>
        string.Equals(h.ScheduleType, ScheduleType.Trim(), StringComparison.OrdinalIgnoreCase));
    private string Role => _teacher ? "teacher" : "student";
    private readonly Func<Task> _refreshReferences;
    public bool CanDownload => _semesters.SelectedId == null || _semesters.SelectedId == _semesters.CurrentId;
    public string Semester => !CanDownload && _semesters.Items.FirstOrDefault(x => x.Id == _semesters.SelectedId) is { } item
        ? Caption(item) : ScheduleDownload.CurrentSemester;
    public ICommand RestoreCommand => _restore;

    private string Caption(SemesterDto item)
        => string.Format(_semesterFormat, item.Term == 1 ? _firstTerm : _secondTerm,
            item.StartYear % 100, (item.StartYear + 1) % 100);

    internal IEnumerable<SemesterOption> SemesterOptions()
    {
        yield return new(null, ScheduleDownload.CurrentSemester, CanDownload);
        foreach (var item in _semesters.Items)
            if (!item.CanDownload)
                yield return new(item.Id, Caption(item), !CanDownload && item.Id == _semesters.SelectedId);
    }

    // значения для запроса к сайту
    private static readonly string[] Defaults = ["лекционное", "постоянное", "зачетов", "экзаменов"];
    private readonly IScheduleDownloadService _service;
    private readonly IDownloadEnvironment _environment;
    private readonly Func<string, string, Task<bool>> _confirm;
    private IReadOnlyList<string> _types = Defaults;
    private IReadOnlyList<string> _savedTypes = [];
    private bool _typesSaveFailed;
    private List<string> _teachers = [];
    private List<string> _units = [];
    private bool _ownTeacher;
    private string _ownTarget = "";
    private string _type = "постоянное";
    private string _target = "";
    private bool _teacher;
    private CancellationTokenSource? _operation;
    private readonly ActionCommand _download;
    private readonly ActionCommand _cancel;

    public event PropertyChangedEventHandler? PropertyChanged;
    public event EventHandler? DownloadsChanged;
    public IReadOnlyList<ScheduleDownloadDto> Downloads { get; private set; } = [];
    public ICommand DownloadCommand => _download;
    public ICommand CancelCommand => _cancel;
    public bool Busy => _operation != null;
    public bool CanEdit => !Busy;
    public bool CanCancel { get; private set; }
    public string Status { get; private set; } = "";
    public bool HasStatus => !CanCancel && Status.Length > 0;
    public string ButtonText { get; private set; } = Common.Download;
    internal bool IsTeacher => _teacher;
    public string Owner => _teacher ? ScheduleDownload.Teacher : ScheduleDownload.Group;
    public string Placeholder => _teacher ? Common.TeacherPlaceholder : Common.DownloadGroupExample;
    public string ScheduleType { get => _type; set => SetText(ref _type, value); }
    public string Target { get => _target; set => SetText(ref _target, value); }

    public DownloadViewModel(IScheduleDownloadService service, IDownloadEnvironment environment,
        Func<string, string, Task<bool>> confirm, Func<Task> refreshReferences)
    {
        _service = service;
        _environment = environment;
        _confirm = confirm;
        _refreshReferences = refreshReferences;
        var cached = CleanTypes(environment.ReadTypes());
        _savedTypes = cached;
        if (cached.Length > 0) _types = cached;
        _download = new ActionCommand(async () => await DownloadAsync(), () => CanEdit && CanDownload);
        _restore = new ActionCommand(async () => await RestoreAsync(), () => CanEdit);
        _cancel = new ActionCommand(Cancel, () => CanCancel);
    }

    private void Changed([CallerMemberName] string? name = null)
        => PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(name));

    private void SetText(ref string field, string? value, [CallerMemberName] string? name = null)
    {
        value ??= "";
        if (field == value) return;
        field = value;
        Changed(name);
        if (!Busy) ShowStatus("");
    }

    public void ApplyProfile(bool teacher, string target, IEnumerable<string> teachers, IEnumerable<string> units)
    {
        if (Busy) return;
        _ownTeacher = teacher;
        _ownTarget = target;
        UpdateReferences(teachers, units);
        var saved = _environment.Restore(teacher, target);
        _teacher = saved.IsTeacher;
        ScheduleType = saved.Type;
        Target = saved.Target;
        Changed(nameof(Owner));
        Changed(nameof(Placeholder));
        ShowStatus("");
    }

    public void UpdateReferences(IEnumerable<string> teachers, IEnumerable<string> units)
    {
        _teachers = teachers.ToList();
        _units = units.ToList();
    }

    public void Choose(int field, string value)
    {
        if (Busy) return;
        if (field == 0) ScheduleType = value;
        else if (field == 2) Target = value;
    }

    internal void ChooseOwner(bool teacher)
    {
        if (Busy || _teacher == teacher) return;
        _teacher = teacher;
        Changed(nameof(Owner));
        Changed(nameof(Placeholder));
        if (Target != QuestionnaireTargetNormalizer.EmptyTarget)
            Target = _teacher == _ownTeacher ? _ownTarget : "";
        ShowStatus("");
    }

    public bool HasNoDownloads(int field) => !CanDownload && (field switch
    {
        0 => !SemesterHistory.Any(),
        2 => !TypeHistory.Any(),
        _ => false
    });

    private IEnumerable<string> TargetChoices()
    {
        var items = TypeHistory.Where(h => h.Role == Role).Select(h => h.Target ?? "");
        if (CanDownload)
            items = items.Concat(_teacher ? _teachers : _units)
                .Concat(Downloads.Where(d => d.IsTeacher == _teacher).Select(d => d.Target));
        return items.Where(s => !string.IsNullOrWhiteSpace(s) && s != QuestionnaireTargetNormalizer.EmptyTarget)
            .Distinct(StringComparer.CurrentCultureIgnoreCase)
            .OrderBy(s => s, StringComparer.CurrentCultureIgnoreCase);
    }

    public List<string> Choices(int field, string query)
    {
        IEnumerable<string> items = field switch
        {
            0 => CanDownload ? _types : SemesterHistory.Select(h => h.ScheduleType ?? "")
                .Where(s => s.Length > 0).Distinct(StringComparer.CurrentCultureIgnoreCase),
            2 => TargetChoices(),
            _ => Array.Empty<string>()
        };
        var result = items.Where(s => s.Contains(query, StringComparison.CurrentCultureIgnoreCase)).ToList();
        if (field == 2 && !HasNoDownloads(field)) result.Insert(0, QuestionnaireTargetNormalizer.EmptyTarget);
        return result;
    }

    public async Task LoadLocalAsync()
    {
        _semesters = await _service.GetDownloadSemestersAsync();
        Changed(nameof(Semester));
        Changed(nameof(CanDownload));
        _download.Refresh();
        _history = await _service.GetHistoryAsync();
        Downloads = await _service.GetDownloadsAsync();
        Changed(nameof(Downloads));
        DownloadsChanged?.Invoke(this, EventArgs.Empty);
    }

    internal async Task ChooseSemesterAsync(int? id)
    {
        if (Busy || (id.HasValue && !_semesters.Items.Any(x => x.Id == id && !x.CanDownload))) return;
        using var operation = new CancellationTokenSource();
        _operation = operation;
        try
        {
            BusyChanged();
            ShowStatus("");
            await _service.SelectSemesterAsync(id);
            Downloads = [];
            _history = [];
            DownloadsChanged?.Invoke(this, EventArgs.Empty);
            await LoadLocalAsync();
        }
        catch (Exception ex) { ShowStatus(string.Format(UiMessages.SemesterOpenFailed, ErrorMessages.Describe(ex))); }
        finally
        {
            _operation = null;
            BusyChanged();
        }
    }

    private async Task RestoreAsync()
    {
        if (Busy) return;
        using var operation = new CancellationTokenSource();
        _operation = operation;
        try
        {
            BusyChanged();
            ShowStatus("");
            if (string.IsNullOrWhiteSpace(ScheduleType)) throw new AppInputException(AppErrorCode.SCHEDULE_TYPE_REQUIRED);
            Target = QuestionnaireTargetNormalizer.Normalize(Target, !_teacher);
            bool all = Target == QuestionnaireTargetNormalizer.EmptyTarget;
            bool sourceTeacher = _teacher;
            int pages = TypeHistory.Count(h => h.Role == Role && h.MatchesTarget(Target));
            if (pages == 0 && all)
            {
                sourceTeacher = !_teacher;
                pages = TypeHistory.Count(h => h.Role == (sourceTeacher ? "teacher" : "student"));
            }
            if (pages == 0)
            {
                ShowStatus(UiMessages.NoDownloadHistory);
                return;
            }
            string who = all ? (_teacher ? UiMessages.AllTeachers : UiMessages.AllGroups) : Target;
            string message = sourceTeacher == _teacher
                ? string.Format(UiMessages.ConfirmRestore, Semester, ScheduleType.Trim(), who)
                : string.Format(UiMessages.ConfirmIndirectRestore, Semester, ScheduleType.Trim(), who,
                    sourceTeacher ? UiMessages.TeachersSource : UiMessages.GroupsSource, pages);
            if (!await _confirm(UiMessages.RestoreTitle, message)) return;
            ShowStatus(UiMessages.Restoring);
            int count = await _service.RestoreAsync(ScheduleType, sourceTeacher, Target, operation.Token);
            if (count == 0)
            {
                ShowStatus(UiMessages.NoDownloadHistory);
                return;
            }
            try
            {
                await LoadLocalAsync();
                await _refreshReferences();
                _environment.Remember(_ownTeacher, _ownTarget, new DownloadSelection(ScheduleType.Trim(), _teacher, Target));
            }
            catch (Exception ex)
            {
                ShowStatus(string.Format(UiMessages.RestoredRefreshFailed, ErrorMessages.Describe(ex)));
                return;
            }
            ShowStatus(string.Format(UiMessages.RestoreSuccess, count));
        }
        catch (Exception ex) { ShowStatus(string.Format(UiMessages.RestoreFailed, ErrorMessages.Describe(ex))); }
        finally
        {
            _operation = null;
            BusyChanged();
        }
    }

    private static string[] CleanTypes(IEnumerable<string> types)
        => types.Where(x => !string.IsNullOrWhiteSpace(x)).Select(x => x.Trim())
            .Distinct(StringComparer.OrdinalIgnoreCase).ToArray();

    private void UpdateTypes(IReadOnlyList<string> types)
    {
        var values = CleanTypes(types);
        if (values.Length == 0) return;
        _types = values;
        _typesSaveFailed = false;
        if (_savedTypes.SequenceEqual(values, StringComparer.Ordinal)) return;
        try
        {
            _environment.SaveTypes(values);
            _savedTypes = values;
        }
        catch (Exception ex)
        {
            System.Diagnostics.Debug.WriteLine(ex);
            _typesSaveFailed = true;
        }
    }

    private void ShowStatus(string message, bool retry = false, bool loading = false)
    {
        Status = message;
        ButtonText = retry ? Common.Retry : Common.Download;
        CanCancel = loading;
        Changed(nameof(Status));
        Changed(nameof(HasStatus));
        Changed(nameof(ButtonText));
        Changed(nameof(CanCancel));
        _cancel.Refresh();
    }

    private void BusyChanged()
    {
        Changed(nameof(Busy));
        Changed(nameof(CanEdit));
        _restore.Refresh();
        _download.Refresh();
    }

    public async Task DownloadAsync()
    {
        if (Busy || !CanDownload) return;
        _typesSaveFailed = false;
        using var operation = new CancellationTokenSource();
        _operation = operation;
        try
        {
            BusyChanged();
            if (string.IsNullOrWhiteSpace(ScheduleType)) throw new AppInputException(AppErrorCode.SCHEDULE_TYPE_REQUIRED);
            Target = QuestionnaireTargetNormalizer.Normalize(Target, !_teacher);
            var selection = new DownloadSelection(ScheduleType.Trim(), _teacher, Target);
            _environment.Remember(_ownTeacher, _ownTarget, selection);
            var result = await FetchAsync(selection, operation.Token);
            operation.Token.ThrowIfCancellationRequested();
            if (result == null) return;
            var summary = _service.InspectDownload(result);
            if (summary.LessonCount == 0)
            {
                ShowStatus(UiMessages.NoLessonsToSave, true);
                return;
            }
            bool accepted = false;
            if (summary.IsPartial)
            {
                ShowStatus(string.Format(UiMessages.RecordsReceived, summary.LessonCount));
                accepted = await _confirm(UiMessages.PartialScheduleTitle,
                    UiMessages.ConfirmPartialSchedule);
                if (!accepted)
                {
                    ShowStatus(UiMessages.DownloadStoppedUnchanged, true);
                    return;
                }
            }
            else if (Downloads.Any(d => d.IsTeacher == result.IsTeacher && d.ScheduleType == result.ScheduleType &&
                result.Pages.Any(p => QuestionnaireTargetNormalizer.Equivalent(d.Target, p.Owner.Name, !result.IsTeacher)))
                || _history.Any(h => h.Role == (_teacher ? "teacher" : "student")
                && string.Equals(h.ScheduleType, result.ScheduleType, StringComparison.OrdinalIgnoreCase)
                && result.Pages.Any(p => QuestionnaireTargetNormalizer.Equivalent(h.Target, p.Owner.Name, !_teacher)
                    && h.ExternalId == p.Owner.ExternalId && _semesters.Items.Any(s => s.Id == h.SemesterId &&
                       ((p.Period?.Start ?? p.Slots?.FirstOrDefault()?.Date) is DateOnly date
                           ? date >= s.StartsOn && date < s.EndsBefore : s.CanDownload)))))
            {
                ShowStatus("");
                if (!await _confirm(UiMessages.UpdateScheduleTitle,
                    UiMessages.ConfirmScheduleUpdate)) return;
            }
            operation.Token.ThrowIfCancellationRequested();
            ShowStatus(UiMessages.Saving);
            await _service.SaveDownloadAsync(result, accepted, operation.Token);
            try
            {
                await LoadLocalAsync();
                await _refreshReferences();
            }
            catch (Exception ex)
            {
                ShowStatus(string.Format(UiMessages.SavedOpenFailed, ErrorMessages.Describe(ex)));
                return;
            }
            string message = summary.IsPartial ? string.Format(UiMessages.PartialSave, summary.LessonCount) : UiMessages.DownloadSuccess;
            var other = _semesters.Items.FirstOrDefault(s => !s.CanDownload && result.Pages.Any(p =>
                (p.Period?.Start ?? p.Slots?.FirstOrDefault()?.Date) is DateOnly d && d >= s.StartsOn && d < s.EndsBefore));
            if (other != null) message = string.Format(UiMessages.SelectSemesterToView, message, Caption(other));
            ShowStatus(message);
        }
        catch (OperationCanceledException) when (operation.IsCancellationRequested)
        {
            ShowStatus(UiMessages.DownloadCancelled, true);
        }
        catch (AppInputException ex) { ShowStatus(ErrorMessages.Describe(ex)); }
        catch (Exception ex) { ShowStatus(string.Format(UiMessages.DownloadFailed, ErrorMessages.Describe(ex)), true); }
        finally
        {
            _operation = null;
            BusyChanged();
            if (_typesSaveFailed)
            {
                Status = string.Format(UiMessages.TypesSaveFailed, Status).Trim();
                Changed(nameof(Status));
                Changed(nameof(HasStatus));
            }
        }
    }

    public void Cancel()
    {
        if (!CanCancel) return;
        ShowStatus(UiMessages.Cancelling);
        _operation?.Cancel();
    }

    private async Task<ScheduleDownloadDto?> FetchAsync(DownloadSelection selection, CancellationToken token)
    {
        while (true)
        {
            token.ThrowIfCancellationRequested();
            if (_environment.Offline)
            {
                ShowStatus(UiMessages.Offline, true);
                return null;
            }
            ShowStatus(UiMessages.Downloading, loading: true);
            try
            {
                return await _service.DownloadScheduleAsync(selection.Type, selection.IsTeacher, selection.Target,
                    cancellationToken: token, onTypesRead: UpdateTypes);
            }
            catch (Exception ex) when (token.IsCancellationRequested &&
                ex is SourceDataException or IOException or InvalidDataException or HttpRequestException or TimeoutException)
            {
                throw new OperationCanceledException(null, ex, token);
            }
            catch (Exception ex) when (ex is SourceDataException or InvalidDataException)
            {
                ShowStatus(ErrorMessages.Describe(ex), true);
                return null;
            }
            catch (Exception ex) when (!token.IsCancellationRequested &&
                ex is HttpRequestException or OperationCanceledException or IOException or TimeoutException)
            {
                System.Diagnostics.Debug.WriteLine(ex);
                token.ThrowIfCancellationRequested();
                if (_environment.Offline) continue;
                string message = ex switch
                {
                    HttpRequestException { StatusCode: { } code } => string.Format(UiMessages.ScheduleHttpError, (int)code),
                    OperationCanceledException or TimeoutException => UiMessages.ScheduleTimeout,
                    _ => UiMessages.ConnectionError
                };
                ShowStatus(message);
                bool retry = await _confirm("", string.Format(UiMessages.RetryPrompt, message));
                if (!retry)
                {
                    ShowStatus(UiMessages.DownloadStopped, true);
                    return null;
                }
            }
        }
    }

    private sealed class ActionCommand(Action run, Func<bool> enabled) : ICommand
    {
        public event EventHandler? CanExecuteChanged;
        public bool CanExecute(object? parameter) => enabled();
        public void Execute(object? parameter) { if (enabled()) run(); }
        public void Refresh() => CanExecuteChanged?.Invoke(this, EventArgs.Empty);
    }
}
