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
    private const string Student = "группа";
    private const string Current = "текущий";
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
        ? Caption(item) : Current;
    public ICommand RestoreCommand => _restore;

    private static string Caption(SemesterDto item)
        => $"{(item.Term == 1 ? "I" : "II")} сем. {item.StartYear % 100:00}-{(item.StartYear + 1) % 100:00} гг.";

    private const string Teacher = "преподаватель";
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
    public string ButtonText { get; private set; } = "Загрузить";
    public string Owner => _teacher ? Teacher : Student;
    public string Placeholder => _teacher ? "Фамилия И.О." : "напр., 2-41х";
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
        else if (field == 1 && _teacher != (value == Teacher))
        {
            _teacher = value == Teacher;
            Changed(nameof(Owner));
            Changed(nameof(Placeholder));
            if (Target != QuestionnaireTargetNormalizer.EmptyTarget)
                Target = _teacher == _ownTeacher ? _ownTarget : "";
            ShowStatus("");
        }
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
            1 => new[] { Student, Teacher },
            2 => TargetChoices(),
            3 => new[] { Current }.Concat(_semesters.Items.Where(x => !x.CanDownload).Select(Caption)),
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

    public async Task ChooseSemesterAsync(string value)
    {
        if (Busy) return;
        int? id = value == Current ? null : _semesters.Items.FirstOrDefault(x => Caption(x) == value)?.Id;
        if (value != Current && id == null) return;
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
        catch (Exception ex) { ShowStatus($"Не удалось открыть семестр.\n{ex.Message}"); }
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
            if (string.IsNullOrWhiteSpace(ScheduleType)) throw new ArgumentException("Укажите тип расписания.");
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
                ShowStatus("Для выбранных параметров нет прошлых загрузок.");
                return;
            }
            string who = all ? (_teacher ? "все преподаватели" : "все группы") : Target;
            string message = $"Семестр: {Semester}\n, тип: {ScheduleType.Trim()}\n, для: {who}.";
            if (sourceTeacher != _teacher)
            {
                string source = sourceTeacher ? "преподавателей" : "групп";
                message += $"\n\nПрямых загрузок нет. Восстановить все страницы {source} этого типа " +
                    $"за выбранный семестр ({pages})? В них могут быть не все занятия.";
            }
            message += "\n\nЛокальные правки на этих страницах будут перезаписаны.";
            if (!await _confirm("Восстановить из истории?", message)) return;
            ShowStatus("Восстановление...");
            int count = await _service.RestoreAsync(ScheduleType, sourceTeacher, Target, operation.Token);
            if (count == 0)
            {
                ShowStatus("Для выбранных параметров нет прошлых загрузок.");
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
                ShowStatus($"Восстановлено, но не удалось обновить экран.\n{ex.Message}");
                return;
            }
            ShowStatus($"Расписание успешно восстановлено из истории! Страниц: {count}.");
        }
        catch (Exception ex) { ShowStatus($"Не удалось восстановить расписание.\n{ex.Message}"); }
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
        ButtonText = retry ? "Повторить" : "Загрузить";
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
            if (string.IsNullOrWhiteSpace(ScheduleType)) throw new ArgumentException("Укажите тип расписания.");
            Target = QuestionnaireTargetNormalizer.Normalize(Target, !_teacher);
            var selection = new DownloadSelection(ScheduleType.Trim(), _teacher, Target);
            _environment.Remember(_ownTeacher, _ownTarget, selection);
            var result = await FetchAsync(selection, operation.Token);
            operation.Token.ThrowIfCancellationRequested();
            if (result == null) return;
            var summary = _service.InspectDownload(result);
            if (summary.LessonCount == 0)
            {
                ShowStatus("Нет занятий с пригодными данными для сохранения.", true);
                return;
            }
            bool accepted = false;
            if (summary.IsPartial)
            {
                ShowStatus($"Получено записей: {summary.LessonCount}");
                accepted = await _confirm("Неполное расписание",
                    "Сохранить неполное расписание? Нераспознанные занятия будут показаны исходным текстом. Полученные страницы заменят прежние, включая локальные правки.");
                if (!accepted)
                {
                    ShowStatus("Загрузка остановлена. Сохранённые данные не изменены.", true);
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
                if (!await _confirm("Обновить расписание?",
                    "Совпадающие страницы того же семестра будут перезаписаны вместе с локальными правками. Продолжить?")) return;
            }
            operation.Token.ThrowIfCancellationRequested();
            ShowStatus("Сохранение...");
            await _service.SaveDownloadAsync(result, accepted, operation.Token);
            try
            {
                await LoadLocalAsync();
                await _refreshReferences();
            }
            catch (Exception ex)
            {
                ShowStatus($"Сохранено, но не удалось открыть расписание.\n{ex.Message}");
                return;
            }
            string message = summary.IsPartial ? $"Сохранено частично. Записей: {summary.LessonCount}" : "Загрузка прошла успешно!";
            var other = _semesters.Items.FirstOrDefault(s => !s.CanDownload && result.Pages.Any(p =>
                (p.Period?.Start ?? p.Slots?.FirstOrDefault()?.Date) is DateOnly d && d >= s.StartsOn && d < s.EndsBefore));
            if (other != null) message += $" Для просмотра выберите {Caption(other)}";
            ShowStatus(message);
        }
        catch (OperationCanceledException) when (operation.IsCancellationRequested)
        {
            ShowStatus("Загрузка отменена.", true);
        }
        catch (ArgumentException ex) { ShowStatus(ex.Message); }
        catch (Exception ex) { ShowStatus($"Не удалось завершить загрузку.\n{ex.Message}", true); }
        finally
        {
            _operation = null;
            BusyChanged();
            if (_typesSaveFailed)
            {
                Status = (Status + " Не удалось сохранить список типов для следующего запуска.").Trim();
                Changed(nameof(Status));
                Changed(nameof(HasStatus));
            }
        }
    }

    public void Cancel()
    {
        if (!CanCancel) return;
        ShowStatus("Отмена...");
        _operation?.Cancel();
    }

    private async Task<ScheduleDownloadDto?> FetchAsync(DownloadSelection selection, CancellationToken token)
    {
        while (true)
        {
            token.ThrowIfCancellationRequested();
            if (_environment.Offline)
            {
                ShowStatus("Подключение к сети отсутствует. Проверьте соединение", true);
                return null;
            }
            ShowStatus("Идёт загрузка", loading: true);
            try
            {
                return await _service.DownloadScheduleAsync(selection.Type, selection.IsTeacher, selection.Target,
                    cancellationToken: token, onTypesRead: UpdateTypes);
            }
            catch (Exception ex) when (token.IsCancellationRequested &&
                ex is IOException or HttpRequestException or TimeoutException)
            {
                throw new OperationCanceledException(token);
            }
            catch (InvalidDataException ex)
            {
                ShowStatus(ex.Message, true);
                return null;
            }
            catch (Exception ex) when (!token.IsCancellationRequested &&
                ex is HttpRequestException or OperationCanceledException or IOException or TimeoutException)
            {
                token.ThrowIfCancellationRequested();
                if (_environment.Offline) continue;
                string message = ex switch
                {
                    HttpRequestException { StatusCode: { } code } => $"Сайт расписания вернул ошибку HTTP {(int)code}.",
                    OperationCanceledException or TimeoutException => "Сайт расписания не ответил вовремя.",
                    _ => "Ошибка подключения к сайту."
                };
                ShowStatus(message);
                bool retry = await _confirm("", message + " Повторить?");
                if (!retry)
                {
                    ShowStatus("Загрузка остановлена.", true);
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
