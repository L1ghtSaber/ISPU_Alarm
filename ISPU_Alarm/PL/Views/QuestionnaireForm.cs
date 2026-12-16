using System.Globalization;
using ISPU_Alarm.AppCore.Helpers;
using ISPU_Alarm.PL.Helpers;
using ISPU_Alarm.PL.ViewModels;

namespace ISPU_Alarm.PL.Views;

public sealed class QuestionnaireForm : ContentView
{
    private readonly QuestionnaireViewModel _vm;
    private readonly Page _page;
    private readonly Label _roleValue;
    private readonly Label _targetLabel;
    private readonly Entry _target;
    private readonly Border _roleList;
    private readonly Border _targetList;
    private readonly VerticalStackLayout _roles = new() { Spacing = 0 };
    private readonly VerticalStackLayout _suggestions = new();
    private readonly ImageButton _roleArrow;
    private readonly ImageButton _targetArrow;
    private readonly Entry[,] _entries = new Entry[2,5];
    private readonly bool[,] _valid = new bool[2,5];
    private readonly Grid _body;
    private readonly AbsoluteLayout _root;
    private readonly Border _roleField;
    private readonly Border _targetField;
    private readonly ScrollView _scroll;
    private bool _updating;
    public bool Busy { get; private set; }
    public bool IsSaved => _vm.IsSaved;
    public event EventHandler? Saved;

    private static readonly string[] DurationLabels = ["На сборы...", "На дорогу...",
        "Дополнительно перед занятиями...", "На д/з...", "На сон..."];
    private static readonly string[] TimeLabels = ["Просыпаюсь...", "Выхожу...", "Готов(а) к занятиям...",
        "Начинаю заниматься д/з...", "Ложусь спать..."];

    public QuestionnaireForm(QuestionnaireViewModel vm, Page page)
    {
        _vm = vm;
        _page = page;
        BindingContext = vm;
        _root = new AbsoluteLayout();
        _body = new Grid { RowDefinitions = { new RowDefinition(GridLength.Star), new RowDefinition(GridLength.Auto) },
            RowSpacing = 6, Padding = new Thickness(8, 12, 8, 6), MaximumWidthRequest = 960,
            HorizontalOptions = LayoutOptions.Center };
        HorizontalOptions = LayoutOptions.Fill;
        var top = new Grid { ColumnDefinitions = { new ColumnDefinition(GridLength.Star), new ColumnDefinition(GridLength.Star) },
            RowDefinitions = { new RowDefinition(GridLength.Auto), new RowDefinition(GridLength.Auto),
                new RowDefinition(GridLength.Auto), new RowDefinition(GridLength.Auto) }, ColumnSpacing = 16, RowSpacing = 6 };
        _roleValue = UiElements.Text("студент", 16);
        _roleValue.Margin = new Thickness(8,0,0,0);
        _roleArrow = UiElements.Icon("action_dropdown.png", "Выбрать роль", 36, 8);
        _roleArrow.Clicked += (_, _) => ToggleRole();
        var roleTap = new TapGestureRecognizer();
        roleTap.Tapped += (_, _) => ToggleRole();
        _roleValue.GestureRecognizers.Add(roleTap);
        UiElements.Add(top, UiElements.Text("Кто я:", 20), 0, 0);
        _roleField = UiElements.Field(FieldGrid(_roleValue, _roleArrow), 3);
        UiElements.Add(top, _roleField, 0, 1);
        _roleList = UiElements.Field(new ScrollView { Content = _roles, VerticalScrollBarVisibility = ScrollBarVisibility.Never }, 3);
        _roleList.IsVisible = false;
        _roleList.ZIndex = 10;
        _targetLabel = UiElements.Text("Я в группе...", 20);
        _target = UiElements.Input("например, 2-45");
        _targetArrow = UiElements.Icon("action_dropdown.png", "Выбрать группу или преподавателя", 36, 8);
        _targetArrow.Clicked += (_, _) => ToggleTarget();
        _target.TextChanged += (_, _) =>
        {
            if (_updating || Busy) return;
            _vm.TargetText = _target.Text ?? "";
            ShowTargets(_target.Text);
        };
        _target.Completed += (_, _) => CloseLists();
        UiElements.Add(top, _targetLabel, 1, 0);
        _targetField = UiElements.Field(UiElements.TextFieldGrid(_target, _targetArrow, 3), 3);
        UiElements.Add(top, _targetField, 1, 1);
        _targetList = UiElements.Field(new ScrollView { Content = _suggestions, VerticalScrollBarVisibility = ScrollBarVisibility.Default }, 3);
        _targetList.IsVisible = false;
        _targetList.ZIndex = 10;
        var heading = UiElements.Text("Время", 22);
        heading.HorizontalTextAlignment = TextAlignment.Center;
        Grid.SetColumnSpan(heading, 2);
        UiElements.Add(top, heading, 2, 0);
        var timeGrid = new Grid { ColumnDefinitions = { new ColumnDefinition(GridLength.Star),
            new ColumnDefinition(new GridLength(4)), new ColumnDefinition(GridLength.Star) }, ColumnSpacing = 6, RowSpacing = 6 };
        for (int i = 0; i < 11; i++) timeGrid.RowDefinitions.Add(new RowDefinition(GridLength.Auto));
        var left = UiElements.Text("Сколько мне нужно минут...", 17, true);
        var right = UiElements.Text("Во сколько я...", 17, true);
        left.HorizontalTextAlignment = right.HorizontalTextAlignment = TextAlignment.Center;
        UiElements.Add(timeGrid, left, 0, 0);
        UiElements.Add(timeGrid, right, 0, 2);
        UiElements.Add(timeGrid, UiElements.Line(4, true), 1, 1, 10);
        for (int i = 0; i < 5; i++)
        {
            var durationLabel = UiElements.Text(DurationLabels[i], 14, true);
            var timeLabel = UiElements.Text(TimeLabels[i], 14, true);
            durationLabel.MinimumHeightRequest = timeLabel.MinimumHeightRequest = 25;
            durationLabel.VerticalTextAlignment = timeLabel.VerticalTextAlignment = TextAlignment.Start;
            UiElements.Add(timeGrid, durationLabel, i * 2 + 1, 0);
            UiElements.Add(timeGrid, timeLabel, i * 2 + 1, 2);
            UiElements.Add(timeGrid, CreateTimeField(0, i), i * 2 + 2, 0);
            UiElements.Add(timeGrid, CreateTimeField(1, i), i * 2 + 2, 2);
        }
        Grid.SetColumnSpan(timeGrid, 2);
        UiElements.Add(top, timeGrid, 3, 0);
        // форма прокручивается, кнопки остаются над панелью навигации
        _scroll = new ScrollView { Content = top, VerticalScrollBarVisibility = ScrollBarVisibility.Default };
        _scroll.Scrolled += (_, _) => PositionLists();
        UiElements.Add(_body, _scroll, 0, 0);
        var actions = new Grid { ColumnDefinitions = { new ColumnDefinition(GridLength.Star), new ColumnDefinition(GridLength.Star) } };
        var cancel = UiElements.Icon("action_decline.png", "Отменить изменения", 56, 4);
        cancel.HorizontalOptions = LayoutOptions.Start;
        cancel.Clicked += async (_, _) => await CancelAsync();
        var save = UiElements.Icon("action_confirm.png", "Сохранить анкету", 56, 4);
        save.HorizontalOptions = LayoutOptions.End;
        save.Clicked += async (_, _) => await SaveAsync();
        UiElements.Add(actions, cancel, 0, 0);
        UiElements.Add(actions, save, 0, 1);
        UiElements.Add(_body, actions, 1, 0);
        var host = new Grid();
        host.Children.Add(_body);
        AbsoluteLayout.SetLayoutFlags(host, Microsoft.Maui.Layouts.AbsoluteLayoutFlags.All);
        AbsoluteLayout.SetLayoutBounds(host, new Rect(0, 0, 1, 1));
        _root.Children.Add(host);
        _root.Children.Add(_roleList);
        _root.Children.Add(_targetList);
        _root.SizeChanged += (_, _) =>
        {
            if (_root.Width > 0) _body.WidthRequest = Math.Min(_root.Width, 960);
            Dispatcher.Dispatch(PositionLists);
        };
        _roleField.SizeChanged += (_, _) => PositionLists();
        _targetField.SizeChanged += (_, _) => PositionLists();
        Content = _root;
        _body.IsEnabled = false;
    }

    private static Grid FieldGrid(View value, View arrow)
    {
        var grid = new Grid { ColumnDefinitions = { new ColumnDefinition(GridLength.Star), new ColumnDefinition(GridLength.Auto) },
            MinimumHeightRequest = 42 };
        UiElements.Add(grid, value, 0, 0);
        UiElements.Add(grid, arrow, 0, 1);
        return grid;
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
        if (_root.Width <= 0 || _root.Height <= 0 || anchor.Width <= 0) return;
        double x = 0, y = 0;
        for (Element? current = anchor; current != null && current != _root; current = current.Parent)
        {
            if (current is VisualElement visual) { x += visual.X; y += visual.Y; }
            if (current is ScrollView scroll) { x -= scroll.ScrollX; y -= scroll.ScrollY; }
        }
        if (y + anchor.Height <= 0 || y >= _root.Height) { CloseLists(); return; }
        double below = Math.Max(0, _root.Height - y - anchor.Height);
        double above = Math.Max(0, y);
        bool opensUp = below < Math.Min(requestedHeight, 76) && above > below;
        double height = Math.Min(requestedHeight, opensUp ? above : below);
        if (height < 28) { CloseLists(); return; }
        AbsoluteLayout.SetLayoutBounds(list, new Rect(x, opensUp ? y - height : y + anchor.Height - 2, anchor.Width, height));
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
        _target.Placeholder = _vm.IsStudent ? "например, 2-45" : "Фамилия И.О.";
        _target.Text = _vm.TargetText;
        _updating = false;
    }

    private View CreateTimeField(int column, int index)
    {
        var entry = UiElements.Input(column == 0 ? "например, 60" : "ЧЧ:ММ", 17);
        entry.Keyboard = column == 0 ? Keyboard.Numeric : Keyboard.Text;
        SemanticProperties.SetDescription(entry, column == 0 ? DurationLabels[index] : TimeLabels[index]);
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
        var icon = UiElements.Icon("action_clock.png", "Выбрать время", 36, 8);
        var grid = UiElements.TextFieldGrid(entry, icon);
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
                    // 1440 минут допустимы в тексте, но не представимы в нативном выборе часов
                    if (minutes == 0 && _vm.Durations[index] == 1440 && _valid[column,index]) minutes = 1440;
                    ApplyText(column,index,minutes.ToString(CultureInfo.InvariantCulture), true);
                }
                else ApplyText(column,index,time.ToString(@"hh\:mm"), true);
            }
            catch (Exception ex) { await ShowAlertAsync("Ошибка", ex.Message, "ОК"); }
            finally { Busy = false; }
        };
        return UiElements.Field(grid);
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
