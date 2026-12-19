using Microsoft.Maui.Dispatching;
using ISPU_Alarm.AppCore.Helpers;
using ISPU_Alarm.PL.Helpers;
using ISPU_Alarm.PL.ViewModels;

namespace ISPU_Alarm.PL.Views;

public partial class DownloadPage : ContentView
{
    private readonly DownloadViewModel _vm;
    private readonly Entry?[] _inputs;
    private readonly Border[] _anchors;
    private readonly ImageButton[] _arrows;
    private double _listScrollY;
    private double _listTranslationY;
    private readonly IDispatcherTimer _timer;
    private int _open = -1;
    private int _dots;
    private string _filter = "";

    public DownloadPage(DownloadViewModel vm)
    {
        InitializeComponent();
        _vm = vm;
        BindingContext = vm;
        _inputs = [TypeInput, null, TargetInput];
        _anchors = [TypeField, OwnerField, TargetField];
        _arrows = [TypeArrow, OwnerArrow, TargetArrow];
        _scroll.Scrolled += (_, e) =>
            ChoicePanel.TranslationY = _listTranslationY + _listScrollY - e.ScrollY;
        _viewport.SizeChanged += (_, _) => Dispatcher.Dispatch(PositionChoices);
        _root.SizeChanged += (_, _) =>
        {
            if (_root.Width > 0) _body.WidthRequest = Math.Min(_root.Width, 960);
            Dispatcher.Dispatch(PositionChoices);
        };
        for (int i = 0; i < _anchors.Length; i++)
        {
            int field = i;
            _anchors[field].SizeChanged += (_, _) => PositionChoices();
            _arrows[field].Clicked += (_, _) =>
            {
                if (_open == field) CloseList();
                else ShowList(field, "");
            };
            if (_inputs[i] is not Entry input) continue;
            input.TextChanged += (_, e) => Changed(field, e.NewTextValue ?? "");
            input.Focused += (_, _) => CloseList();
            input.Completed += (_, _) => CloseList();
        }
        _timer = Dispatcher.CreateTimer();
        _timer.Interval = TimeSpan.FromMilliseconds(250);
        _timer.Tick += (_, _) =>
        {
            if (!CancelPanel.IsVisible) return;
            _dots = (_dots + 1) % 4;
            AnimationText.Text = "Идёт загрузка" + new string('.', _dots);
        };
        _vm.PropertyChanged += (_, args) =>
        {
            if (args.PropertyName == nameof(DownloadViewModel.Busy) && _vm.Busy) EndEditing();
            if (args.PropertyName != nameof(DownloadViewModel.CanCancel)) return;
            _timer.Stop();
            if (_vm.CanCancel)
            {
                _dots = 0;
                AnimationText.Text = "Идёт загрузка";
                _timer.Start();
            }
        };
    }

    internal async void RefreshTypes()
    {
        await _vm.RefreshTypesAsync();
        if (_open == 0) ShowList(0, _filter);
    }

    private void Changed(int field, string text)
    {
        if (!_vm.Busy && _inputs[field]?.IsFocused == true) ShowList(field, text.Trim());
    }

    private void OnOwnerTapped(object? sender, TappedEventArgs e)
    {
        if (_vm.Busy) return;
        if (_open == 1) CloseList();
        else ShowList(1, "");
    }

    private void ShowList(int field, string query)
    {
        if (_vm.Busy) return;
        CloseList();
        if (field == 1)
        {
            TypeInput.Unfocus();
            TargetInput.Unfocus();
        }
        var results = _vm.Choices(field, query);
        if (results.Count == 0) return;
        _open = field;
        _filter = query;
        string current = ((field == 1 ? OwnerInput.Text : _inputs[field]?.Text) ?? "").Trim();
        string? selected = results.FirstOrDefault(value =>
            value.Equals(current, StringComparison.CurrentCultureIgnoreCase))
            ?? results.FirstOrDefault(value => value != QuestionnaireTargetNormalizer.EmptyTarget &&
                value.Contains(current, StringComparison.CurrentCultureIgnoreCase));
        Choices.Children.Clear();
        foreach (string value in results)
            AddChoice(Choices, value, () => Pick(field, value), value == selected);
        _arrows[field].Rotation = 180;
        ChoicePanel.IsVisible = true;
        PositionChoices();
        if (ChoiceScroll.ScrollY > 0) _ = ChoiceScroll.ScrollToAsync(0, 0, false);
    }

    private void Pick(int field, string value)
    {
        CloseList();
        _inputs[field]?.Unfocus();
        _vm.Choose(field, value);
    }

    private void CloseList()
    {
        if (_open >= 0) _arrows[_open].Rotation = 0;
        ChoicePanel.IsVisible = false;
        _open = -1;
    }

    private void PositionChoices()
    {
        if (_open < 0) return;
        int count = (Choices.Children.Count + 1) / 2;
        PositionList(ChoicePanel, _anchors[_open], Math.Min(168, 6 + count * 37));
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

    internal void EndEditing()
    {
        _vm.StopCatalog();
        CloseList();
        foreach (var input in _inputs) input?.Unfocus();
    }
}
