using static ISPU_Alarm.AppCore.Interfaces.DTO.EditorState;
using ISPU_Alarm.AppCore.Interfaces.DTO;
using ISPU_Alarm.AppCore.Interfaces.Services;
using ISPU_Alarm.PL.Services;
using System.Globalization;
using ISPU_Alarm.AppCore.Helpers;
using ISPU_Alarm.PL.Helpers;
using ISPU_Alarm.PL.ViewModels;
using static ISPU_Alarm.PL.ViewModels.EditorViewModel;
using static ISPU_Alarm.PL.Controls.EditorFields;
using static ISPU_Alarm.PL.Helpers.DrawableElement;

namespace ISPU_Alarm.PL.Views;

public partial class EditorPage : ContentView
{
    private readonly EditorViewModel _vm;
    internal event Func<string, Task>? Saved;
    private bool _busy;
    private readonly AppShell _page;
    private readonly ScheduleViewModel _calendar;
    private VerticalStackLayout _target = null!;
    private string _prefix = "";
    private bool _initialized;
    private static readonly CultureInfo Russian = CultureInfo.GetCultureInfo("ru-RU");
    internal event Action<int>? ActionChanged;
    internal EditorRequest? Request { get; private set; }
    internal bool ListVisible => Popup.IsVisible;
    private Label? _groupName;
    private Dictionary<string, Entry> _intervalInputs => _active.Intervals;
    private bool _updatingInterval;
    private Label? _nextSignal { get => _active.NextSignal; set => _active.NextSignal = value; }

    public EditorPage(AppShell page, ScheduleViewModel calendar, IEditorService db)
    {
        _vm = new(db);
        Loaded += (_, _) =>
        {
            if (Window == null) return;
            Window.Stopped -= OnStopped;
            Window.Stopped += OnStopped;
        };
        _page = page;
        _calendar = calendar;
        InitializeComponent();
        Parameters.Spacing = 0;
        BindingContext = _vm;
        Scroll.Scrolled += (_, e) =>
        {
            if (Popup.IsVisible) Popup.TranslationY = _listTranslationY + _listScrollY - e.ScrollY;
        };
        Viewport.SizeChanged += (_, _) => Dispatcher.Dispatch(PositionList);
        ListSpace.SizeChanged += (_, _) => RevealList();
        SizeChanged += (_, _) =>
        {
            if (Width > 0) Body.WidthRequest = Math.Min(Width, 960);
        };
    }

    private sealed record FormState(int Tab, string Entity, string Mode,
        EditorRequest? Request, EditorRow Values);

    private sealed class FormView(string entity)
    {
        public string Entity { get; } = entity;
        public Grid Header { get; } = Columns(1, 1);
        public VerticalStackLayout Fields { get; } = new() { Spacing = 6 };
        public Dictionary<string, Entry> Intervals { get; } = [];
        public Label? NextSignal;
        public List<Action>? Updates;
        public FormState? Snapshot;
        public bool Dirty;
    }

    // активная форма события тоже входит в лимит
    private readonly Dictionary<string, FormView> _forms = [];
    private FormView _active = null!;
    private List<Action>? _updates => _active.Updates;
    private bool _updatingForm;
    private int _revision = -1;

    private bool Edited(FormView source)
    {
        if (_updatingForm || source != _active) return false;
        source.Dirty = true;
        return true;
    }

    private void RemoveForm(FormView form)
    {
        _forms.Remove(form.Entity);
        Selectors.Children.Remove(form.Header);
        Parameters.Children.Remove(form.Fields);
    }

    private void ClearForms()
    {
        _active = null!;
        _forms.Clear();
        Selectors.Children.Clear();
        Parameters.Children.Clear();
        _target = null!;
        _groupName = null;
    }

    private bool CanBindFields()
    {
        var state = _vm.State;
        if (state.Entity is not (Lesson or Personal or Alarm)) return false;
        if (!state.Single) return false;
        if (state.Get("Изменить", "Все") != "Все") return false;
        if (state.Get("Действие", "Отменить один раз") != "Отменить один раз") return false;
        if (state.Entity == Lesson && state.Get("Пары", "Одна") != "Одна") return false;
        if (state.Get("section/Паузы") == "1") return false;
        if (state.Get("section/Исключения") == "1") return false;
        if (state.Get("section/Периодичность") == "1") return false;
        if (state.Entity == Alarm && (state.Get("section/Сигнал") == "1" ||
            state.Get("section/Повтор сигнала") == "1" || state.Get("section/Отключение") == "1" ||
            state.Get("section/Расчёт по анкете") == "1")) return false;
        return true;
    }

    private static bool? MultilineSource(EditorRequest? request) =>
        request?.Lesson is { IsRecognized: false } lesson ? lesson.SourceText.Contains('\n') : null;

    private bool CanUpdate(FormView view, FormState form)
    {
        if (view.Updates == null || !CanBindFields()) return false;
        var state = _vm.State;
        var old = form.Values;
        if (state.Entity == Lesson)
        {
            if (old.Get("Кто", "Группа") != state.Get("Кто", "Группа")) return false;
            if (MultilineSource(form.Request) != MultilineSource(_vm.Request)) return false;
        }
        if (state.Deleting) return true;
        if (state.Entity is (Personal or Alarm) &&
            old.Get("Событие", "Однокр.") != state.Get("Событие", "Однокр.")) return false;
        if (state.Entity != Alarm) return true;
        string kind = state.Get("Тип", Kinds[0]);
        if (kind != old.Get("Тип", Kinds[0]) ||
            (old.Get("mode") is "wake_up" or "homework") != (AlarmTypes.Length == Kinds.Length))
            return false;
        if (kind == Kinds[1])
        {
            if (old.Get("К чему", Lesson) != state.Get("К чему", Lesson)) return false;
            if ((old.Get("Момент", "До") == "В") != (state.Get("Момент", "До") == "В")) return false;
        }
        if (kind == Kinds[2] && old.Get("Расчёт", "По анкете") != state.Get("Расчёт", "По анкете"))
            return false;
        return true;
    }

    private bool MatchesForm(FormState form)
    {
        var request = _vm.Request;
        if (form.Request != request)
        {
            if (form.Request?.Lesson is not { } old || request?.Lesson is not { } lesson ||
                form.Request != (request with { Lesson = old }) ||
                old != (lesson with { Groups = old.Groups, Teachers = old.Teachers }) ||
                !old.Groups.SequenceEqual(lesson.Groups) || !old.Teachers.SequenceEqual(lesson.Teachers))
                return false;
        }
        var values = _vm.Data.Values;
        return form.Values.Count == values.Count &&
            form.Values.All(pair => values.TryGetValue(pair.Key, out var value) && value == pair.Value);
    }

    internal void Open(EditorRequest? request)
    {
        Request = request;
        try { _vm.Data.Reload(); }
        catch (Exception e)
        {
            _initialized = false;
            ClearForms();
            Accept.IsEnabled = false;
            _ = _page.ShowDialogAsync("Не удалось открыть редактор", e.Message, "ОК");
            return;
        }
        _vm.Open(request, _vm.Data.Own);
        if (request != null)
        {
            _vm.State.Set("Неделя", _calendar.EditorWeek(request));
            _vm.State.Set("Семестр", _calendar.EditorTerm(request.SemesterId));
            if (request.EventId is int id && !_vm.State.Adding && _vm.Data.Rows(_vm.State.Entity).FirstOrDefault(r => r.Id == id) is { } row)
            {
                _vm.Data.SelectRow(row);
                _vm.Attach(request);
                _vm.State.Set("occurrence", request.Start.ToString("s"));
                _vm.State.Set("Повторение", request.Start.ToString("dd.MM.yyyy"));
                if (_vm.State.Entity == Lesson && request.Owner != null)
                {
                    _vm.State.Set("Кто", request.IsTeacher ? Teacher : "Группа");
                    _vm.State.Set(_vm.State.OwnerKey, request.Owner.Name);
                }
            }
            _vm.State.Set("preview", "1");
        }
        _initialized = true;
        Render(true, opening: true);
    }

    internal void SelectAction(int index)
    {
        if (_busy || !_initialized) return;
        _vm.State.Select(index);
        Render(true);
    }

    private View? _anchor;
    private ImageButton? _openArrow;
    private double _listHeight;
    private double _listScrollY;
    private double _listTranslationY;
    private int _selectedRow;

    internal void CloseList()
    {
        _anchor = null;
        if (_openArrow != null) _openArrow.Rotation = 0;
        _openArrow = null;
        Popup.IsVisible = ListSpace.IsVisible = false;
        Options.Children.Clear();
    }

    private void OnDismiss(object? sender, TappedEventArgs args)
    {
        if (_anchor == null) return;
        if (args.GetPosition(_anchor) is Point p && p.X >= 0 && p.X <= _anchor.Width &&
            p.Y >= 0 && p.Y <= _anchor.Height) return;
        CloseList();
    }

    private Point ListOrigin(View anchor)
    {
        double x = 0, y = anchor.Height - 2 - Scroll.ScrollY;
        for (Element? e = anchor; e != null && e != Scroll; e = e.Parent)
            if (e is VisualElement v) { x += v.X; y += v.Y; }
        return new Point(x, y);
    }

    private void PositionList()
    {
        if (_anchor == null || _anchor.Width <= 0 || Viewport.Height <= 0) return;
        var p = ListOrigin(_anchor);
        double y = Math.Clamp(p.Y, 0, Math.Max(0, Viewport.Height - _listHeight));
        _listScrollY = Scroll.ScrollY;
        _listTranslationY = p.Y - y;
        AbsoluteLayout.SetLayoutBounds(Popup, new Rect(p.X, y, _anchor.Width, _listHeight));
        Popup.TranslationY = _listTranslationY;
    }

    private void RevealList()
    {
        if (_anchor == null || Scroll.Height <= 0) return;
        double overflow = ListOrigin(_anchor).Y + _listHeight - Scroll.Height;
        if (overflow > .5) _ = Scroll.ScrollToAsync(0, Scroll.ScrollY + overflow, false);
        PositionList();
    }

    private void ShowList(View anchor, string[] values, Action<string> select, string selected,
        bool colors = false, bool literal = false, ImageButton? arrow = null, bool typing = false)
    {
        bool toggleOff = !typing && _anchor == anchor && Popup.IsVisible;
        CloseList();
        if (toggleOff) return;
        if (values.Length == 0 || anchor.Width <= 0) return;
        _anchor = anchor;
        _openArrow = arrow;
        if (arrow != null) arrow.Rotation = 180;
        var chosen = selected.Split('|', StringSplitOptions.RemoveEmptyEntries);
        _selectedRow = Math.Max(0, Array.FindIndex(values,
            item => chosen.Contains(item, StringComparer.OrdinalIgnoreCase)));
        int rows = Math.Clamp((int)((Scroll.Height - anchor.Height - 3) / 37), 1, 4);
        _listHeight = 3 + Math.Min(rows, values.Length) * 37;
        foreach (string value in values)
        {
            if (Options.Children.Count > 0)
            {
                var line = Line(1);
                line.Margin = new Thickness(8, 0);
                Options.Children.Add(line);
            }
            bool bold = chosen.Contains(value, StringComparer.OrdinalIgnoreCase);
            var item = Option(literal ? value : Caption(value), () => { CloseList(); select(value); }, bold, 16, list: true);
            item.Padding = new Thickness(8, 4);
            item.MinimumHeightRequest = 36;
            item.HeightRequest = 36;
            item.LineBreakMode = LineBreakMode.TailTruncation;
            item.HandlerChanged += (_, _) =>
            {
#if ANDROID
                if (item.Handler?.PlatformView is Android.Widget.Button native)
                    native.Gravity = Android.Views.GravityFlags.Left | Android.Views.GravityFlags.CenterVertical;
#elif WINDOWS
                if (item.Handler?.PlatformView is Microsoft.UI.Xaml.Controls.Button native)
                    native.HorizontalContentAlignment = Microsoft.UI.Xaml.HorizontalAlignment.Left;
#endif
            };
            if (colors && Types.Contains(value))
                item.BackgroundColor = LessonTypeColorizer.ToColor(LessonTypeNormalizer.Parse(value));
            Options.Children.Add(item);
        }
        // резервируем место под последним полем, чтобы список всегда раскрывался вниз
        ListSpace.HeightRequest = _listHeight;
        ListSpace.IsVisible = ListOrigin(anchor).Y + _listHeight > Scroll.Height;
        PositionList();
        Popup.IsVisible = true;
        Dispatcher.Dispatch(() =>
        {
            if (_anchor != anchor) return;
            RevealList();
            _ = OptionsScroll.ScrollToAsync(0, Math.Max(0, _selectedRow - rows + 1) * 37, false);
        });
    }

    private void Render(bool first = false, bool opening = false)
    {
        StopAudio();
        double offset = first ? 0 : Scroll.ScrollY;
        CloseList();
        var state = _vm.State;
        ActionChanged?.Invoke(state.Tab);
        if (_revision != _vm.Data.DataRevision)
        {
            ClearForms();
            _revision = _vm.Data.DataRevision;
        }

        bool isEvent = state.Entity is Lesson or Personal or Alarm;
        var view = _forms.GetValueOrDefault(state.Entity);
        if (!isEvent && _active?.Entity == state.Entity) view = _active;
        bool switching = view != _active;
        bool same = false, update = false;
        if (view?.Snapshot is { } form && !_busy && !view.Dirty && (opening || switching) &&
            form.Tab == state.Tab && form.Mode == state.Mode)
        {
            same = MatchesForm(form);
            update = !same && CanUpdate(view, form);
        }

        if (_active != null && switching)
        {
            var outgoing = _active;
            _active = null!;
            if (_forms.ContainsKey(outgoing.Entity) && !outgoing.Dirty)
            {
                outgoing.Fields.IsVisible = outgoing.Header.IsVisible = false;
            }
            else RemoveForm(outgoing);
        }

        if (!same && !update)
        {
            if (view != null)
            {
                _active = null!;
                RemoveForm(view);
            }
            _active = new FormView(state.Entity);
            if (CanBindFields()) _active.Updates = [];
            if (isEvent) _forms.Add(state.Entity, _active);
            BuildControls();
        }
        else
        {
            _active = view!;
            _target = _active.Fields;
            _prefix = "";
            _groupName = null;
            _updatingForm = true;
            try
            {
                if (update)
                    foreach (var apply in _active.Updates!) apply();
                if (switching) _active.Fields.IsVisible = _active.Header.IsVisible = true;
            }
            finally { _updatingForm = false; }
        }
        if (!same) _active.Snapshot = new(state.Tab, state.Entity, state.Mode, _vm.Request, _vm.Data.Values);
        Confirmation.IsVisible = !_vm.State.Reading;
        Accept.Source = WillDelete ? "action_delete.png" : "action_confirm_small.png";
        SemanticProperties.SetDescription(Accept, WillDelete ? "Удалить" : "Подтвердить");
        RefreshPreview();
        Dispatcher.Dispatch(() => _ = Scroll.ScrollToAsync(0, offset, false));
    }

    private void BuildControls()
    {
        var header = _active.Header;
        header.ColumnSpacing = 16;
        Grid.SetColumnSpan(header, 2);
        Selectors.Children.Add(header);
        Parameters.Children.Add(_active.Fields);
        Add(header, Choice(_vm.State.Entity, "Выберите сущность", (anchor, arrow) =>
            ShowList(anchor, _vm.State.Entities, value => { _vm.State.Select(_vm.State.Tab, value); Render(true); }, _vm.State.Entity, arrow: arrow),
            primary: true), 0, 0);
        Add(header, Choice(_vm.State.Mode, "Выберите режим", (anchor, arrow) =>
            ShowList(anchor, _vm.State.Modes, value => { if (_vm.State.Mode != value) { DiscardFiles(); _vm.Attach(null); _vm.State.Mode = value; _vm.State.Reset(); } Render(true); }, _vm.State.Mode, arrow: arrow),
            primary: true), 0, 1);
        _groupName = null;
        _target = _active.Fields;
        _prefix = "";
        BuildForm();
    }

    private void OnStopped(object? sender, EventArgs args)
    {
        if (IsVisible && _initialized) Leave();
    }

    internal void Leave()
    {
        CloseList();
        StopAudio();
        if (_initialized) SaveDraft();
    }

    private void SaveDraft()
    {
        try { _vm.Data.Persist(); }
        catch (Exception e) { _ = _page.ShowDialogAsync("Не удалось сохранить черновик", e.Message, "ОК"); }
    }

    private void DiscardFiles()
    {
        if (_vm.State.Entity == Tune)
            foreach (string path in _vm.State.Items("files"))
                if (!_vm.Data.Rows(Tune).Any(r => r["path"] == path)) MelodyAudio.Remove(path);
    }

    private void OnCancel(object? sender, EventArgs args)
    {
        if (_busy) return;
        StopAudio();
        DiscardFiles();
        _vm.State.Reset();
        _vm.Attach(null);
        SaveDraft();
        Render(true);
    }

    private async void OnConfirm(object? sender, EventArgs args)
    {
        if (!_initialized || _busy || _vm.State.Reading) return;
        _busy = true;
        StopAudio();
        try
        {
            if (PendingAudio)
            {
                await PrepareAudioAsync(null);
                return;
            }
            RefreshPreview();
            if (!Accept.IsEnabled) return;
            if (WillDelete && !await _page.ShowDialogAsync(DeleteQuestion(), _vm.State.Entity + ". " + CountLabel.Text +
                "\n" + Warning(), "Удалить", "Отмена")) return;
            if (!_vm.State.Deleting)
            {
                foreach (var item in _vm.Data.Plan.SelectMany(_vm.Data.Missing).Distinct())
                    if (!await _page.ShowDialogAsync("Добавить в справочник?", item.Entity + " / " + item.Name, "Добавить", "Отмена")) return;
                if ((!_vm.State.Single || _vm.Data.Plan.Count > 1) &&
                    !await _page.ShowDialogAsync("Подтвердить действие?", Operation.Text, "Да", "Отмена")) return;
            }
            if (_vm.State.Entity == Tune && !_vm.State.Deleting)
                foreach (var row in _vm.Data.Plan)
                    if ((_vm.State.Adding || _vm.State.Items("files").Length > 0) &&
                        (!AudioSelection.Allowed(row["file_name"]) || !AudioSelection.Allowed(row["path"]) ||
                         !File.Exists(MelodyAudio.Resolve(row["path"]))))
                        throw new IOException("Выберите поддерживаемый аудиофайл заново.");
            foreach (string path in _vm.Data.Save()) MelodyAudio.Remove(path);
            _vm.Attach(null);
            SaveDraft();
            if (Saved != null)
            {
                try { await Saved(_vm.State.Entity); }
                catch (Exception e) { await _page.ShowDialogAsync("Сохранено. Не удалось обновить списки", e.Message, "ОК"); }
            }
            _vm.Data.Reload();
            Render(true);
        }
        catch (Exception ex)
        {
            await _page.ShowDialogAsync("Редактор", ex.Message, "ОК");
            try { _vm.Data.Reload(); Render(); }
            catch (Exception error)
            {
                Accept.IsEnabled = false;
                await _page.ShowDialogAsync("Не удалось обновить данные", error.Message, "ОК");
            }
        }
        finally { _busy = false; }
    }

    private string Read(string key, string initial = "") => _vm.State.Get(_prefix + key, initial);
    private void Put(View view) => _target.Children.Add(view);
    private void Change(string key, string value)
    {
        if (key is "Запись" or "Загрузка" && !_vm.State.Adding && _vm.State.Single)
        {
            if (_vm.Data.Rows(_vm.State.Entity).FirstOrDefault(r => r["label"] == value) is not { } row) return;
            DiscardFiles();
            _vm.Data.SelectRow(row);
            _vm.Attach(null);
            Render(opening: _vm.State.Entity is Lesson or Personal or Alarm);
            return;
        }
        _vm.State.Set(key, value);
        Render();
    }

    private void Fold(string title, string summary, Action body, bool expanded = false)
    {
        string key = _prefix + "section/" + title;
        bool open = _vm.State.Get(key, expanded ? "1" : "0") == "1";
        Put(Section(title, summary, open, () => Change(key, open ? "0" : "1"), out var info));
        if (info != null && !open) _updates?.Add(() =>
        {
            static string Count(int n) => n == 0 ? "Нет" : n.ToString();
            var state = _vm.State;
            string text = title switch
            {
                "Периодичность" => state.Get("Частота", Frequencies[1]),
                "Паузы" or "Исключения" => Count(state.Items(title).Length),
                "Сигнал" => state.Get("Звук", "Вкл.") == "Вкл." ? _vm.Data.TuneLabel : "Без звука",
                "Повтор сигнала" => state.Get("Повтор", "Выкл."),
                "Отключение" => state.Get("Мини-игра", "Выкл.") == "Вкл." ? "Мини-игра" : "Обычное",
                _ => summary
            };
            info.Text = Caption(text);
        });
        if (open) body();
    }

    private string Pick(string title, string[] values, string? initial = null, string? hint = null, string? label = null)
    {
        initial ??= values.FirstOrDefault() ?? "";
        string value = Read(title, initial);
        Put(Row(label ?? title, ChoiceField(title, values, value,
            hint ?? "Выберите " + (label ?? title).ToLowerInvariant(), initial)));
        return value;
    }

    private View ChoiceField(string title, string[] values, string value, string hint, string initial = "")
    {
        string key = _prefix + title;
        var field = Choice(value, hint, (anchor, arrow) =>
        {
            string[] options = value.Length > 0 && !values.Contains(value, StringComparer.OrdinalIgnoreCase)
                ? [value, .. values] : values;
            ShowList(anchor, options, item => Change(key, item), value, options.Contains(Types[0]), arrow: arrow);
        }, out var label);
        _updates?.Add(() =>
        {
            string next = _vm.State.Get(key, initial);
            if (next == value) return;
            value = next;
            label.Text = value == "" ? Hint(hint) : Caption(value);
            label.SetDynamicResource(Label.TextColorProperty, value == "" ? "UiHint" : "UiForeground");
        });
        return field;
    }

    private string Switches(string title, string[] values, string? initial = null)
    {
        string key = _prefix + title;
        string selected = _vm.State.Get(key, initial ?? values.FirstOrDefault() ?? "");
        List<Button>? buttons = _updates != null ? [] : null;
        var segments = Segments(values, v => v == selected, v => Change(key, v), buttons: buttons);
        if (buttons != null) _updates?.Add(() =>
        {
            string next = _vm.State.Get(key, initial ?? values.FirstOrDefault() ?? "");
            if (next == selected) return;
            selected = next;
            for (int i = 0; i < buttons.Count; i++) SetOption(buttons[i], values[i], selected == values[i]);
        });
        SemanticProperties.SetHint(segments, "выберите вариант. " + title);
        Put(Row(title, segments));
        return selected;
    }

    private bool Toggle(string title, bool on = false) => Switches(title, ["Вкл.", "Выкл."], on ? "Вкл." : "Выкл.") == "Вкл.";

    private void Write(string title, string hint, string value = "", bool multiline = false)
    {
        hint = Hint(hint);
        string key = _prefix + title;
        var source = _active;
        if (multiline)
        {
            var editor = new Editor { Text = _vm.State.Get(key, value), Placeholder = hint, MinimumHeightRequest = 76,
                FontSize = 17, Margin = 0, AutoSize = EditorAutoSizeOption.TextChanges,
                BackgroundColor = Colors.Transparent };
            editor.SetDynamicResource(Editor.TextColorProperty, "UiForeground");
            editor.SetDynamicResource(Editor.PlaceholderColorProperty, "UiHint");
            editor.SetDynamicResource(Editor.FontFamilyProperty, "UiFont");
            _updates?.Add(() => editor.Text = _vm.State.Get(key, value));
            editor.TextChanged += (_, e) =>
            {
                if (!Edited(source)) return;
                _vm.State.Set(key, e.NewTextValue ?? "");
                RefreshPreview();
            };
            SemanticProperties.SetHint(editor, hint);
            Put(Row(title, Underlined(editor), wide: true));
            return;
        }
        var input = Input(hint, 17);
        input.Text = _vm.State.Get(key, value);
        _updates?.Add(() => input.Text = _vm.State.Get(key, value));
        SemanticProperties.SetHint(input, hint);
        input.TextChanged += (_, e) =>
        {
            if (_updatingInterval || !Edited(source)) return;
            _vm.State.Set(key, e.NewTextValue ?? "");
            if (_vm.State.Entity == Personal && _vm.State.Single && key is ("Начало" or "Конец" or "Длительность"))
                SyncInterval(key);
            if (_groupName != null) _groupName.Text = GroupName();
            RefreshPreview();
        };
        Put(Row(title, Field(input)));
    }

    private void Search(string title, string[] choices, string hint, bool multiple = false, string? storage = null)
    {
        hint = Hint(hint);
        var source = _active;
        string key = _prefix + (storage ?? title);
        var input = Input(hint, 17);
        SemanticProperties.SetHint(input, hint);
        input.Text = _vm.State.Get(multiple ? key + "/query" : key);
        var arrow = Icon("action_dropdown.png", "Выбрать. " + title, 36, 8);
        var field = Field(TextFieldGrid(input, arrow, 2));
        var selected = _vm.State.Items(key);
        void Choose(string value)
        {
            if (string.IsNullOrWhiteSpace(value)) return;
            if (multiple)
            {
                _vm.State.Set(key + "/query", "");
                value = string.Join("|", selected.Append(value.Trim().Replace("|", "")).Distinct(StringComparer.OrdinalIgnoreCase));
            }
            Change(key, value);
        }
        void Suggest(string[] values, bool typing = false) => ShowList(field, values, Choose, _vm.State.Get(key),
            colors: choices == Types, literal: true, arrow: arrow, typing: typing);
        input.TextChanged += (_, e) =>
        {
            if (!Edited(source)) return;
            string query = e.NewTextValue ?? "";
            _vm.State.Set(multiple ? key + "/query" : key, query);
            if (key == "Запись") _vm.State.Set("id", "");
            if (!multiple) RefreshPreview();
            if (query.Length == 0) { CloseList(); return; }
            Suggest(choices.Where(v => v.Contains(query, StringComparison.OrdinalIgnoreCase)).ToArray(), typing: true);
        };
        input.Completed += (_, _) => { if (source != _active) return; CloseList(); Choose(input.Text ?? ""); };
        arrow.Clicked += (_, _) =>
        {
            var options = _vm.State.Items(key).Where(item => !choices.Contains(item, StringComparer.OrdinalIgnoreCase));
            Suggest(choices.Concat(options).ToArray());
        };
        var container = Row(title, field);
        if (!multiple)
        {
            Put(container);
            _updates?.Add(() =>
            {
                if (key == "Запись") choices = Records();
                input.Text = _vm.State.Get(key);
            });
            return;
        }

        var stack = new VerticalStackLayout { Spacing = 4 };
        var items = new List<(Label Label, ImageButton Remove)>();
        void ShowSelected()
        {
            while (items.Count > selected.Length)
            {
                stack.Children.RemoveAt(items.Count - 1);
                items.RemoveAt(items.Count - 1);
            }
            while (items.Count < selected.Length)
            {
                int index = items.Count;
                string item = selected[index];
                var label = Text(item, 16);
                label.Margin = new Thickness(8, 0);
                label.MinimumHeightRequest = 42;
                label.VerticalTextAlignment = TextAlignment.Center;
                var remove = Icon("action_delete.png", "Удалить из списка " + item, 44, 10);
                remove.VerticalOptions = LayoutOptions.Center;
                remove.Clicked += (_, _) =>
                {
                    if (index >= selected.Length) return;
                    string current = selected[index];
                    Change(key, string.Join("|", selected.Where(v => v != current)));
                };
                items.Add((label, remove));
                var row = Columns(0, 1);
                Add(row, remove, 0, 0);
                Add(row, Field(label), 0, 1);
                stack.Children.Add(row);
            }
            for (int i = 0; i < items.Count; i++)
            {
                if (items[i].Label.Text == selected[i]) continue;
                items[i].Label.Text = selected[i];
                SemanticProperties.SetDescription(items[i].Remove, "Удалить из списка " + selected[i]);
            }
            if (items.Count > 0 && stack.Parent == null) AttachDetails(container, stack);
            if (stack.Parent != null)
            {
                stack.IsVisible = items.Count > 0;
                container.RowSpacing = stack.IsVisible ? stack.Spacing : 0;
            }
        }
        ShowSelected();
        Put(container);
        _updates?.Add(() =>
        {
            input.Text = _vm.State.Get(key + "/query");
            selected = _vm.State.Items(key);
            ShowSelected();
        });
    }

    private static bool ParseDate(string value, out DateTime date) =>
        DateTime.TryParseExact(value, "dd.MM.yyyy", Russian, DateTimeStyles.None, out date);

    private View Temporal(string title, bool date, string initial = "", string? duration = null)
    {
        string key = _prefix + title;
        var source = _active;
        string hint = Hint(date ? "ДД.ММ.ГГГГ" : duration ?? "ЧЧ:ММ");
        var input = Input(hint, 17);
        input.Text = _vm.State.Get(key, initial);
        _updates?.Add(() => input.Text = _vm.State.Get(key, initial));
        if (_vm.State.Entity == Personal && _vm.State.Single) _intervalInputs[key] = input;
        SemanticProperties.SetHint(input, hint);
        var button = Icon(date ? "action_calendar.png" : "action_clock.png", "Выбрать. " + title, 36, 7);
        var grid = TextFieldGrid(input, button);
        var day = Text("", 13);
        if (date)
        {
            var picker = new DatePicker { Opacity = 0, InputTransparent = true,
                WidthRequest = 1, HeightRequest = 1, MinimumWidthRequest = 0, MinimumHeightRequest = 0 };
            Add(grid, picker, 0, 2);
            picker.DateSelected += (_, e) =>
            {
                if (source == _active && e.NewDate is DateTime chosen) input.Text = chosen.ToString("dd.MM.yyyy");
            };
            button.Clicked += (_, _) =>
            {
                picker.Date = ParseDate(input.Text ?? "", out var dateValue) ? dateValue : null;
                picker.IsOpen = true;
            };
            void ShowDay() => day.Text = ParseDate(input.Text ?? "", out var value) ? value.ToString("dddd", Russian) :
                input.Text?.Length == 10 ? "Проверьте дату" : "";
            ShowDay();
            input.TextChanged += (_, _) => ShowDay();
        }
        else button.Clicked += async (_, _) => await ChooseTimeAsync(input, button, duration);
        input.TextChanged += (_, e) =>
        {
            if (_updatingInterval || !Edited(source)) return;
            _vm.State.Set(key, e.NewTextValue ?? "");
            if (_vm.State.Entity == Personal && _vm.State.Single && key is ("Начало" or "Конец" or "Длительность"))
                SyncInterval(key);
            if (_groupName != null) _groupName.Text = GroupName();
            RefreshPreview();
        };
        var stack = new VerticalStackLayout();
        stack.Children.Add(Field(grid));
        if (date) stack.Children.Add(day);
        return stack;
    }

    private void DateField(string title = "Дата", string initial = "") => Put(Row(title, Temporal(title, true, initial)));
    private void TimeField(string title, string initial = "") => Put(Row(title, Temporal(title, false, initial)));

    private void DurationField(string title, string format, string initial = "")
        => Put(Row(title, Temporal(title, false, initial, format)));

    private void Interval(string from, string to, string start = "", string end = "", string? duration = null)
        => Put(BoundsRow(from, Temporal(from, false, start, duration), to, Temporal(to, false, end, duration)));

    private View ScoreField(string title, string hint)
    {
        hint = Hint(hint);
        string key = _prefix + title;
        var entry = Input(hint, 17);
        entry.Keyboard = Keyboard.Numeric;
        entry.Text = _vm.State.Get(key);
        SemanticProperties.SetHint(entry, hint);
        var source = _active;
        entry.TextChanged += (_, e) =>
        {
            if (!Edited(source)) return;
            _vm.State.Set(key, e.NewTextValue ?? "");
            RefreshPreview();
        };
        return Field(entry);
    }

    private async Task ChooseTimeAsync(Entry input, View icon, string? format, bool positive = false)
    {
        CloseList();
        input.Unfocus();
        string text = input.Text?.Trim() ?? "";
        bool seconds = format == "ММ:СС";
        bool fullDay = format == "ЧЧ:ММ" && text == "24:00";

        // в полях ММ:СС две позиции штатного пикера означают минуты и секунды
        var parts = text.Split(':');
        bool extended = seconds && parts.Length == 2 && int.TryParse(parts[0], out int minutes) &&
            minutes is >= 24 and <= 99 && int.TryParse(parts[1], out int rest) && rest is >= 0 and < 60;
        if (!TimeSpan.TryParse(text, out var initial) || initial < TimeSpan.Zero || initial.TotalHours >= 24 ||
            fullDay || extended) initial = TimeSpan.Zero;

        var snapshot = _active.Snapshot;
        if (await TimeSelection.ShowAsync(_page, icon, initial) is not TimeSpan result ||
            !ReferenceEquals(snapshot, _active?.Snapshot)) return;
        if (result == TimeSpan.Zero && (fullDay || extended || positive)) return;
        input.Text = result.ToString(@"hh\:mm");
    }
}
