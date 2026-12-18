using System.Globalization;
using ISPU_Alarm.AppCore.Helpers;
using ISPU_Alarm.PL.Helpers;
using ISPU_Alarm.PL.ViewModels;

namespace ISPU_Alarm.PL.Views;

public sealed partial class QuestionnairePage : ContentView
{
    private readonly QuestionnaireViewModel _vm;
    private readonly Page _page;
    private readonly Entry[,] _entries = new Entry[2,5];
    private readonly bool[,] _valid = new bool[2,5];
    private double _listScrollY;
    private double _listTranslationY;
    private bool _updating;
    public bool Busy { get; private set; }
    public bool IsSaved => _vm.IsSaved;
    public event EventHandler? Saved;

    public QuestionnairePage(QuestionnaireViewModel vm, Page page)
    {
        _vm = vm;
        _page = page;
        InitializeComponent();
        BindingContext = vm;

        _roleArrow.Clicked += (_, _) => ToggleRole();
        var roleTap = new TapGestureRecognizer();
        roleTap.Tapped += (_, _) => ToggleRole();
        _roleValue.GestureRecognizers.Add(roleTap);
        _targetArrow.Clicked += (_, _) => ToggleTarget();
        _target.TextChanged += (_, _) =>
        {
            if (_updating || Busy) return;
            _vm.TargetText = _target.Text ?? "";
            ShowTargets(_target.Text);
        };
        _target.Completed += (_, _) => CloseLists();

        ConnectTimeField(0, 0, GetReadyEntry, GetReadyClock);
        ConnectTimeField(1, 0, WakeUpEntry, WakeUpClock);
        ConnectTimeField(0, 1, TravelEntry, TravelClock);
        ConnectTimeField(1, 1, LeaveHomeEntry, LeaveHomeClock);
        ConnectTimeField(0, 2, ExtraEntry, ExtraClock);
        ConnectTimeField(1, 2, ReadyForLessonsEntry, ReadyForLessonsClock);
        ConnectTimeField(0, 3, HomeworkEntry, HomeworkClock);
        ConnectTimeField(1, 3, StartHomeworkEntry, StartHomeworkClock);
        ConnectTimeField(0, 4, SleepEntry, SleepClock);
        ConnectTimeField(1, 4, BedTimeEntry, BedTimeClock);

        _scroll.Scrolled += (_, e) => MoveLists(e.ScrollY);
        _viewport.SizeChanged += (_, _) => Dispatcher.Dispatch(PositionLists);
        CancelButton.Clicked += async (_, _) => await CancelAsync();
        SaveButton.Clicked += async (_, _) => await SaveAsync();
        _root.SizeChanged += (_, _) =>
        {
            if (_root.Width > 0) _body.WidthRequest = Math.Min(_root.Width, 960);
            Dispatcher.Dispatch(PositionLists);
        };
        _roleField.SizeChanged += (_, _) => PositionLists();
        _targetField.SizeChanged += (_, _) => PositionLists();
    }

    private static void AddChoice(VerticalStackLayout list, string text, Action select, bool bold)
    {
        if (list.Children.Count > 0)
        {
            var line = UiElements.Line(1);
            line.Margin = new Thickness(8,0);
            list.Children.Add(line);
        }
        var button = new Button { Text = text, FontSize = 16, BackgroundColor = Colors.Transparent,
            FontAttributes = bold ? FontAttributes.Bold : FontAttributes.None,
            CornerRadius = 0, Padding = new Thickness(8,4), HeightRequest = 36, MinimumHeightRequest = 36, MinimumWidthRequest = 0 };
        button.HandlerChanged += (_, _) =>
        {
#if ANDROID
            if (button.Handler?.PlatformView is Android.Widget.Button native)
                native.Gravity = Android.Views.GravityFlags.Left | Android.Views.GravityFlags.CenterVertical;
#elif WINDOWS
            if (button.Handler?.PlatformView is Microsoft.UI.Xaml.Controls.Button native)
                native.HorizontalContentAlignment = Microsoft.UI.Xaml.HorizontalAlignment.Left;
#endif
        };
        button.SetDynamicResource(Button.TextColorProperty, "UiForeground");
        button.SetDynamicResource(Button.FontFamilyProperty, "UiFont");
        button.Clicked += (_, _) => select();
        list.Children.Add(button);
    }

    private void ToggleRole()
    {
        bool show = !_roleList.IsVisible;
        CloseLists();
        if (show)
        {
            _roles.Children.Clear();
            AddChoice(_roles, "студент", () => ChooseRole(true), _vm.IsStudent);
            AddChoice(_roles, "преподаватель", () => ChooseRole(false), !_vm.IsStudent);
        }
        _roleList.IsVisible = show;
        _roleArrow.Rotation = show ? 180 : 0;
        PositionLists();
    }

    private void ChooseRole(bool student)
    {
        _vm.SelectRole(student);
        RefreshIdentity();
        CloseLists();
    }

    private void ToggleTarget()
    {
        if (_targetList.IsVisible) CloseLists();
        else ShowTargets(null);
    }

    private void ShowTargets(string? filter)
    {
        _roleList.IsVisible = false;
        _roleArrow.Rotation = 0;
        _suggestions.Children.Clear();
        var items = _vm.GetTargetItems(filter);
        var text = (_target.Text ?? "").Trim();
        var highlighted = items.FirstOrDefault(item =>
            string.Equals(item, text, StringComparison.CurrentCultureIgnoreCase));
        // точное совпадение важнее первой подсказки
        highlighted ??= items.FirstOrDefault(item =>
            item != QuestionnaireTargetNormalizer.EmptyTarget &&
            (text.Length == 0 || item.Contains(text, StringComparison.CurrentCultureIgnoreCase)));
        foreach (string item in items)
            AddChoice(_suggestions, item, () =>
            {
                _vm.TargetText = item;
                _updating = true;
                _target.Text = item;
                _updating = false;
                _target.Unfocus();
                CloseLists();
            }, item == highlighted);
        _targetList.IsVisible = true;
        _targetArrow.Rotation = 180;
        PositionLists();
    }

    private void PositionLists()
    {
        if (_roleList.IsVisible) PositionList(_roleList, _roleField, 80);
        if (_targetList.IsVisible)
            PositionList(_targetList, _targetField, Math.Min(168, 6 + (_suggestions.Children.Count + 1) / 2 * 37));
    }

    private void PositionList(Border list, View anchor, double requestedHeight)
    {
        if (_viewport.Width <= 0 || _viewport.Height <= 0 || anchor.Width <= 0 || anchor.Height <= 0) return;
        var position = PositionInViewport(anchor);
        double x = position.X, y = position.Y;
        double below = Math.Max(0, _viewport.Height - y - anchor.Height);
        double above = Math.Max(0, y);
        bool opensUp = below < Math.Min(requestedHeight, 76) && above > below;
        double height = Math.Min(Math.Min(requestedHeight, _viewport.Height), opensUp ? above : below);
        if (height < 28) height = Math.Min(requestedHeight, _viewport.Height);
        double listY = opensUp ? y - height : y + anchor.Height - 2;
        // базовые границы остаются внутри области, смещение может выходить за её края
        double layoutY = Math.Clamp(listY, 0, Math.Max(0, _viewport.Height - height));
        _listScrollY = _scroll.ScrollY;
        _listTranslationY = listY - layoutY;
        AbsoluteLayout.SetLayoutBounds(list, new Rect(x, layoutY, anchor.Width, height));
        list.TranslationY = _listTranslationY;
    }

    private Point PositionInViewport(VisualElement element)
    {
        double x = 0, y = 0;
        for (Element? current = element; current != null && current != _viewport; current = current.Parent)
        {
            if (current is VisualElement visual) { x += visual.X; y += visual.Y; }
            if (current is ScrollView scroll) { x -= scroll.ScrollX; y -= scroll.ScrollY; }
        }
        return new Point(x, y);
    }

    private void MoveLists(double scrollY)
    {
        // при прокрутке меняется только смещение, а не высота или направление раскрытия
        double offset = _listTranslationY + _listScrollY - scrollY;
        if (_roleList.IsVisible) _roleList.TranslationY = offset;
        if (_targetList.IsVisible) _targetList.TranslationY = offset;
    }

    public void CloseLists()
    {
        _roleList.IsVisible = _targetList.IsVisible = false;
        _roleArrow.Rotation = _targetArrow.Rotation = 0;
    }

    public void EndEditing()
    {
        CloseLists();
        _target.Unfocus();
        foreach (var entry in _entries) entry.Unfocus();
    }

    private void RefreshIdentity()
    {
        _updating = true;
        _roleValue.Text = _vm.IsStudent ? "студент" : "преподаватель";
        _targetLabel.Text = _vm.IsStudent ? "Я в группе..." : "Меня зовут...";
        _target.Placeholder = _vm.IsStudent ? "напр., 2-45х" : "Фамилия И.О.";
        _target.Text = _vm.TargetText;
        _updating = false;
    }

    private void ConnectTimeField(int column, int index, Entry entry, ImageButton icon)
    {
        _entries[column,index] = entry;
        entry.TextChanged += (_, _) =>
        {
            if (_updating || Busy) return;
            ApplyText(column,index,entry.Text, false);
        };
        entry.Unfocused += (_, _) =>
        {
            if (!_updating && !Busy && _valid[column,index]) FormatField(column,index);
        };
        entry.Focused += (_, _) => CloseLists();
        icon.Clicked += async (_, _) =>
        {
            if (Busy) return;
            CloseLists();
            entry.Unfocus();
            Busy = true;
            try
            {
                var initial = column == 0 ? TimeSpan.FromMinutes(_vm.Durations[index] % 1440) : _vm.Times[index];
                if (await TimeSelection.ShowAsync(_page, icon, initial) is not TimeSpan time) return;
                if (column == 0)
                {
                    int minutes = (int)time.TotalMinutes;
                    if (minutes == 0 && _vm.Durations[index] == 1440 && _valid[column,index]) minutes = 1440;
                    ApplyText(column,index,minutes.ToString(CultureInfo.InvariantCulture), true);
                }
                else ApplyText(column,index,time.ToString(@"hh\:mm"), true);
            }
            catch (Exception ex) { await ShowAlertAsync("Ошибка", ex.Message, "ОК"); }
            finally { Busy = false; }
        };
    }

    private static bool ParseClock(string? text, out TimeSpan time)
    {
        time = TimeSpan.Zero;
        if (string.IsNullOrWhiteSpace(text)) return false;
        var parts = text.Trim().Split(':');
        if (parts.Length != 2 || parts[1].Length != 2 || !int.TryParse(parts[0], out int h) ||
            !int.TryParse(parts[1], out int m) || h is < 0 or > 23 || m is < 0 or > 59) return false;
        time = new TimeSpan(h,m,0);
        return true;
    }

    private void ApplyText(int column, int index, string? text, bool formatSource)
    {
        bool valid;
        if (column == 0)
        {
            var raw = (text ?? "").Trim();
            valid = short.TryParse(raw, out short minutes) && minutes is >= 0 and <= 1440;
            if (valid) _vm.SetDuration(index,minutes);
        }
        else
        {
            valid = ParseClock(text, out TimeSpan time);
            if (valid) _vm.SetTime(index,time);
        }
        _valid[column,index] = valid;
        if (!valid) return;
        for (int c = 0; c < 2; c++)
            for (int i = 0; i < 5; i++)
            {
                if (c == column && i == index && !formatSource) continue;
                // незавершённые значения в других полях не затираются
                if (!_valid[c,i] && !(c == column && i == index)) continue;
                FormatField(c,i);
            }
    }

    private void FormatField(int column, int index)
    {
        _updating = true;
        _entries[column,index].Text = column == 0 ? $"{_vm.Durations[index]}" : _vm.Times[index].ToString(@"hh\:mm");
        _valid[column,index] = true;
        _updating = false;
    }

    public async Task InitializeAsync()
    {
        Busy = true;
        _body.IsEnabled = false;
        try
        {
            await _vm.InitializeAsync();
            RefreshIdentity();
            for (int c = 0; c < 2; c++)
                for (int i = 0; i < 5; i++) FormatField(c,i);
            CloseLists();
            _body.IsEnabled = true;
        }
        finally { Busy = false; }
    }

    private async Task ShowAlertAsync(string title, string message, string accept)
    {
        if (_page is AppShell shell) await shell.ShowDialogAsync(title, message, accept);
        else await _page.DisplayAlertAsync(title, message, accept);
    }

    private Task<bool> ConfirmAsync(string title, string message, string accept, string cancel)
        => _page is AppShell shell ? shell.ShowDialogAsync(title, message, accept, cancel)
            : _page.DisplayAlertAsync(title, message, accept, cancel);

    private async Task SaveAsync()
    {
        if (Busy) return;
        CloseLists();
        _target.Unfocus();
        for (int c = 0; c < 2; c++)
            for (int i = 0; i < 5; i++) _entries[c,i].Unfocus();
        for (int c = 0; c < 2; c++)
            for (int i = 0; i < 5; i++)
                if (!_valid[c,i])
                {
                    await ShowAlertAsync("Ошибка", "Проверьте формат времени: длительности от 0 до 1440 минут, время суток ЧЧ:ММ.", "ОК");
                    return;
                }
        Busy = true;
        _body.IsEnabled = false;
        try
        {
            _vm.TargetText = _target.Text ?? "";
            await _vm.SaveAsync();
            RefreshIdentity();
            Saved?.Invoke(this,EventArgs.Empty);
            await ShowAlertAsync("", "Анкета успешно сохранена!", "ОК");
        }
        catch (Exception ex) { await ShowAlertAsync("Ошибка", ex.Message, "ОК"); }
        finally { Busy = false; _body.IsEnabled = true; }
    }

    private async Task CancelAsync()
    {
        if (Busy) return;
        EndEditing();
        Busy = true;
        try
        {
            if (await ConfirmAsync("", "Вы точно хотите сбросить изменения?", "Да", "Нет"))
                await InitializeAsync();
        }
        catch (Exception ex) { await ShowAlertAsync("Ошибка", ex.Message, "ОК"); }
        finally { Busy = false; _body.IsEnabled = true; }
    }
}
