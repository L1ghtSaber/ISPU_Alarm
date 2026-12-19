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
    private const string Student = "студент";
    private const string Teacher = "преподаватель";
    private static readonly string[] Defaults = ["лекционное", "постоянное", "зачетов", "экзаменов"];
    private readonly IScheduleDownloadService _service;
    private readonly IDownloadEnvironment _environment;
    private readonly Func<string, string, Task<bool>> _confirm;
    private IReadOnlyList<string> _types = Defaults;
    private List<string> _teachers = [];
    private List<string> _units = [];
    private bool _ownTeacher;
    private string _ownTarget = "";
    private string _type = "постоянное";
    private string _target = "";
    private bool _teacher;
    private CancellationTokenSource? _catalog;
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
        Func<string, string, Task<bool>> confirm)
    {
        _service = service;
        _environment = environment;
        _confirm = confirm;
        _download = new ActionCommand(async () => await DownloadAsync(), () => CanEdit);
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
        _teachers = teachers.ToList();
        _units = units.ToList();
        var saved = _environment.Restore(teacher, target);
        _teacher = saved.IsTeacher;
        ScheduleType = saved.Type;
        Target = saved.Target;
        Changed(nameof(Owner));
        Changed(nameof(Placeholder));
        ShowStatus("");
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

    public List<string> Choices(int field, string query)
    {
        IEnumerable<string> items = field switch
        {
            0 => _types,
            1 => new[] { Student, Teacher },
            _ => (_teacher ? _teachers : _units)
                .Concat(Downloads.Where(d => d.IsTeacher == _teacher).Select(d => d.Target))
                .Where(s => !string.IsNullOrWhiteSpace(s) && s != QuestionnaireTargetNormalizer.EmptyTarget)
                .Distinct(StringComparer.CurrentCultureIgnoreCase).OrderBy(s => s, StringComparer.CurrentCultureIgnoreCase)
        };
        var result = items.Where(s => s.Contains(query, StringComparison.CurrentCultureIgnoreCase)).ToList();
        if (field == 2) result.Insert(0, QuestionnaireTargetNormalizer.EmptyTarget);
        return result;
    }

    public async Task LoadLocalAsync()
    {
        Downloads = await _service.GetDownloadsAsync();
        Changed(nameof(Downloads));
        DownloadsChanged?.Invoke(this, EventArgs.Empty);
    }

    public async Task RefreshTypesAsync()
    {
        if (_catalog != null || Busy) return;
        using var request = new CancellationTokenSource(TimeSpan.FromSeconds(15));
        _catalog = request;
        try
        {
            if (_environment.Offline) return;
            var types = await _service.GetScheduleTypesAsync(request.Token);
            if (!request.IsCancellationRequested && types.Count > 0) _types = types;
        }
        catch (OperationCanceledException) when (request.IsCancellationRequested) { }
        catch (Exception) { _types = Defaults; }
        finally
        {
            if (_catalog == request) _catalog = null;
        }
    }

    public void StopCatalog()
    {
        var request = _catalog;
        _catalog = null;
        request?.Cancel();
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
        _download.Refresh();
    }

    public async Task DownloadAsync()
    {
        if (Busy) return;
        using var operation = new CancellationTokenSource();
        _operation = operation;
        try
        {
            StopCatalog();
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
                ShowStatus("Нет распознанных занятий для сохранения.", true);
                return;
            }
            bool accepted = false;
            if (summary.IsPartial)
            {
                ShowStatus($"Получено записей: {summary.LessonCount}");
                accepted = await _confirm("Неполное расписание",
                    "Сохранить только распознанные занятия? Для обновлённых страниц они заменят прежние данные.");
                if (!accepted)
                {
                    ShowStatus("Загрузка остановлена. Сохранённые данные не изменены.", true);
                    return;
                }
            }
            operation.Token.ThrowIfCancellationRequested();
            ShowStatus("Сохранение...");
            await _service.SaveDownloadAsync(result, accepted, operation.Token);
            try { await LoadLocalAsync(); }
            catch (Exception ex)
            {
                ShowStatus($"Сохранено, но не удалось открыть расписание. {ex.Message}");
                return;
            }
            ShowStatus(summary.IsPartial ? $"Сохранено частично. Записей: {summary.LessonCount}" : "Загрузка прошла успешно!");
        }
        catch (OperationCanceledException) when (operation.IsCancellationRequested)
        {
            ShowStatus("Загрузка отменена.", true);
        }
        catch (ArgumentException ex) { ShowStatus(ex.Message); }
        catch (Exception ex) { ShowStatus($"Не удалось завершить загрузку. {ex.Message}", true); }
        finally
        {
            _operation = null;
            BusyChanged();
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
                return await _service.DownloadScheduleAsync(selection.Type, selection.IsTeacher, selection.Target, cancellationToken: token);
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
