using ISPU_Alarm.Resources.Strings;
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

        RoleArrow.Clicked += (_, _) => ToggleRole();
        var roleTap = new TapGestureRecognizer();
        roleTap.Tapped += (_, _) => ToggleRole();
        RoleValue.GestureRecognizers.Add(roleTap);
        TargetArrow.Clicked += (_, _) => ToggleTarget();
        Target.TextChanged += (_, _) =>
        {
            if (_updating || Busy) return;
            _vm.TargetText = Target.Text ?? "";
            ShowTargets(Target.Text);
        };
        Target.Completed += (_, _) => CloseLists();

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

        Scroll.Scrolled += (_, e) => MoveLists(e.ScrollY);
        Viewport.SizeChanged += (_, _) => Dispatcher.Dispatch(PositionLists);
        CancelButton.Clicked += async (_, _) => await CancelAsync();
        SaveButton.Clicked += async (_, _) => await SaveAsync();
        Root.SizeChanged += (_, _) =>
        {
            if (Root.Width > 0) Body.WidthRequest = Math.Min(Root.Width, 960);
            Dispatcher.Dispatch(PositionLists);
        };
        RoleField.SizeChanged += (_, _) => PositionLists();
        TargetField.SizeChanged += (_, _) => PositionLists();
    }

    private static void AddChoice(VerticalStackLayout list, string text, Action select, bool bold)
    {
        if (list.Children.Count > 0)
        {
            var line = DrawableElement.Line(1);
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
        bool show = !RoleList.IsVisible;
        CloseLists();
        if (show)
        {
            Roles.Children.Clear();
            AddChoice(Roles, Profile.Student, () => ChooseRole(true), _vm.IsStudent);
            AddChoice(Roles, Profile.Teacher, () => ChooseRole(false), !_vm.IsStudent);
        }
        RoleList.IsVisible = show;
        RoleArrow.Rotation = show ? 180 : 0;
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
        if (TargetList.IsVisible) CloseLists();
        else ShowTargets(null);
    }

    private void ShowTargets(string? filter)
    {
        RoleList.IsVisible = false;
        RoleArrow.Rotation = 0;
        _suggestions.Children.Clear();
        var items = _vm.GetTargetItems(filter);
        var text = (Target.Text ?? "").Trim();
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
                Target.Text = item;
                _updating = false;
                Target.Unfocus();
                CloseLists();
            }, item == highlighted);
        TargetList.IsVisible = true;
        TargetArrow.Rotation = 180;
        PositionLists();
    }

    private void PositionLists()
    {
        if (RoleList.IsVisible) PositionList(RoleList, RoleField, 80);
        if (TargetList.IsVisible)
            PositionList(TargetList, TargetField, Math.Min(168, 6 + (_suggestions.Children.Count + 1) / 2 * 37));
    }

    private void PositionList(Border list, View anchor, double requestedHeight)
    {
        if (Viewport.Width <= 0 || Viewport.Height <= 0 || anchor.Width <= 0 || anchor.Height <= 0) return;
        var position = PositionInViewport(anchor);
        double x = position.X, y = position.Y;
        double below = Math.Max(0, Viewport.Height - y - anchor.Height);
        double above = Math.Max(0, y);
        bool opensUp = below < Math.Min(requestedHeight, 76) && above > below;
        double height = Math.Min(Math.Min(requestedHeight, Viewport.Height), opensUp ? above : below);
        if (height < 28) height = Math.Min(requestedHeight, Viewport.Height);
        double listY = opensUp ? y - height : y + anchor.Height - 2;
        // базовые границы остаются внутри области, смещение может выходить за её края
        double layoutY = Math.Clamp(listY, 0, Math.Max(0, Viewport.Height - height));
        _listScrollY = Scroll.ScrollY;
        _listTranslationY = listY - layoutY;
        AbsoluteLayout.SetLayoutBounds(list, new Rect(x, layoutY, anchor.Width, height));
        list.TranslationY = _listTranslationY;
    }

    private Point PositionInViewport(VisualElement element)
    {
        double x = 0, y = 0;
        for (Element? current = element; current != null && current != Viewport; current = current.Parent)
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
        if (RoleList.IsVisible) RoleList.TranslationY = offset;
        if (TargetList.IsVisible) TargetList.TranslationY = offset;
    }

    public void CloseLists()
    {
        RoleList.IsVisible = TargetList.IsVisible = false;
        RoleArrow.Rotation = TargetArrow.Rotation = 0;
    }

    public void EndEditing()
    {
        CloseLists();
        Target.Unfocus();
        foreach (var entry in _entries) entry.Unfocus();
    }

    private void RefreshIdentity()
    {
        _updating = true;
        RoleValue.Text = _vm.IsStudent ? Profile.Student : Profile.Teacher;
        TargetLabel.Text = _vm.IsStudent ? Profile.GroupLabel : Profile.NameLabel;
        Target.Placeholder = _vm.IsStudent ? Common.GroupExample : Common.TeacherPlaceholder;
        Target.Text = _vm.TargetText;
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
            catch (Exception ex) { await ShowAlertAsync(Common.Error, ErrorMessages.Describe(ex), Common.Ok); }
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
        Body.IsEnabled = false;
        try
        {
            await _vm.InitializeAsync();
            RefreshIdentity();
            for (int c = 0; c < 2; c++)
                for (int i = 0; i < 5; i++) FormatField(c,i);
            CloseLists();
            Body.IsEnabled = true;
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
        Target.Unfocus();
        for (int c = 0; c < 2; c++)
            for (int i = 0; i < 5; i++) _entries[c,i].Unfocus();
        for (int c = 0; c < 2; c++)
            for (int i = 0; i < 5; i++)
                if (!_valid[c,i])
                {
                    await ShowAlertAsync(Common.Error, UiMessages.InvalidProfileTime, Common.Ok);
                    return;
                }
        Busy = true;
        Body.IsEnabled = false;
        try
        {
            _vm.TargetText = Target.Text ?? "";
            await _vm.SaveAsync();
            RefreshIdentity();
            Saved?.Invoke(this,EventArgs.Empty);
            await ShowAlertAsync("", UiMessages.ProfileSaved, Common.Ok);
        }
        catch (Exception ex) { await ShowAlertAsync(Common.Error, ErrorMessages.Describe(ex), Common.Ok); }
        finally { Busy = false; Body.IsEnabled = true; }
    }

    private async Task CancelAsync()
    {
        if (Busy) return;
        EndEditing();
        Busy = true;
        try
        {
            if (await ConfirmAsync("", UiMessages.ResetProfileChanges, Common.Yes, Common.No))
                await InitializeAsync();
        }
        catch (Exception ex) { await ShowAlertAsync(Common.Error, ErrorMessages.Describe(ex), Common.Ok); }
        finally { Busy = false; Body.IsEnabled = true; }
    }
}
