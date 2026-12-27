using System.Globalization;
using ISPU_Alarm.Resources.Strings;
using static ISPU_Alarm.PL.Helpers.DrawableElement;

namespace ISPU_Alarm.PL.Controls;

internal static class EditorFields
{
    private static readonly CultureInfo Russian = CultureInfo.GetCultureInfo("ru-RU");

    public static Grid Columns(params double[] weights)
    {
        var grid = new Grid();
        foreach (double weight in weights)
            grid.ColumnDefinitions.Add(new ColumnDefinition(weight == 0 ? GridLength.Auto :
                new GridLength(weight, GridUnitType.Star)));
        return grid;
    }

    public static void AttachDetails(Grid grid, VerticalStackLayout stack)
    {
        grid.RowDefinitions.Add(new RowDefinition(GridLength.Auto));
        grid.RowDefinitions.Add(new RowDefinition(GridLength.Auto));
        grid.RowSpacing = stack.Spacing;
        Add(grid, stack, 1, 1);
    }

    public static Grid Row(string title, View field, bool wide = false)
    {
        var grid = wide ? Columns(35, 65) : Columns(1, 1);
        grid.ColumnSpacing = wide ? 5 : 16;
        var label = Text(title + ":", 17);
        grid.MinimumHeightRequest = 46;
        label.VerticalOptions = LayoutOptions.Center;
        if (field is VerticalStackLayout stack && stack.Children.Count > 0)
        {
            // подпись относится только к полю, без дня недели и выбранных значений под ним
            var first = (View)stack.Children[0];
            stack.Children.RemoveAt(0);
            field = first;
            if (stack.Children.Count > 0) AttachDetails(grid, stack);
        }
        if (field is Label value && value.Text?.Contains('\n') == true)
        {
            label.VerticalOptions = value.VerticalOptions = LayoutOptions.Start;
            label.Margin = value.Margin = new Thickness(0, 11, 0, 0);
        }
        if (field is Border { Content: Grid content } border && content.Children.FirstOrDefault() is Microsoft.Maui.Controls.Editor)
        {
            label.VerticalOptions = LayoutOptions.Start;
            label.Margin = new Thickness(0, border.StrokeThickness + content.Padding.Top, 0, 0);
        }
        Add(grid, label, 0, 0);
        Add(grid, field, 0, 1);
        return grid;
    }

    public static bool ParseDate(string value, out DateTime date) =>
        DateTime.TryParseExact(value, "dd.MM.yyyy", Russian, DateTimeStyles.None, out date);

    public static VerticalStackLayout DateInput(Entry input, string title, Func<bool>? active = null)
    {
        var button = Icon("action_calendar.png", string.Format(Common.ChooseField, title), 36, 7);
        var grid = TextFieldGrid(input, button);
        var day = Text("", 13);
        var picker = new DatePicker { Opacity = 0, InputTransparent = true,
            WidthRequest = 1, HeightRequest = 1, MinimumWidthRequest = 0, MinimumHeightRequest = 0 };
        Add(grid, picker, 0, 2);
        picker.DateSelected += (_, e) =>
        {
            if ((active == null || active()) && e.NewDate is DateTime chosen) input.Text = chosen.ToString("dd.MM.yyyy", Russian);
        };
        button.Clicked += (_, _) =>
        {
            picker.Date = ParseDate(input.Text ?? "", out var dateValue) ? dateValue : null;
            picker.IsOpen = true;
        };
        void ShowDay() => day.Text = ParseDate(input.Text ?? "", out var value) ? value.ToString("dddd", Russian) :
            input.Text?.Length == 10 ? UiMessages.CheckDate : "";
        ShowDay();
        input.TextChanged += (_, _) => ShowDay();
        return new VerticalStackLayout { Children = { Field(grid), day } };
    }

    public static Grid BoundsRow(string from, View start, string to, View end)
    {
        var grid = Columns(1, 1);
        grid.ColumnSpacing = 16;
        grid.RowSpacing = 4;
        grid.RowDefinitions.Add(new RowDefinition(GridLength.Auto));
        grid.RowDefinitions.Add(new RowDefinition(GridLength.Auto));
        var left = Text(from + ":", 17);
        var right = Text(to + ":", 17);
        left.VerticalTextAlignment = right.VerticalTextAlignment = TextAlignment.End;
        Add(grid, left, 0, 0);
        Add(grid, right, 0, 1);
        Add(grid, start, 1, 0);
        Add(grid, end, 1, 1);
        return grid;
    }

    public static Border PeriodFrame(View content)
    {
        var border = Field(content, 3);
        border.StrokeDashArray = new() { 3, 2 };
        border.Padding = new Thickness(10);
        border.SetDynamicResource(VisualElement.BackgroundColorProperty, "UiBackground");
        return border;
    }

    public static Button Option(string title, Action click, bool selected = false, double size = 15, bool list = false, string? selectedFormat = null)
    {
        var button = new Button
        {
            Text = title, FontSize = size, Padding = new Thickness(3, 5), CornerRadius = 0,
            MinimumHeightRequest = 44, MinimumWidthRequest = 0, LineBreakMode = LineBreakMode.WordWrap
        };
        button.SetDynamicResource(Button.TextColorProperty, "UiForeground");
        button.SetDynamicResource(Button.FontFamilyProperty, "UiFont");
        SetOption(button, title, selected, list, selectedFormat);
        button.Clicked += (_, _) => click();
        return button;
    }

    public static void SetOption(Button button, string title, bool selected, bool list = false, string? selectedFormat = null)
    {
        button.FontAttributes = selected ? FontAttributes.Bold : FontAttributes.None;
        if (selected && !list) button.BackgroundColor = Color.FromArgb("#C8C8C8");
        else button.SetDynamicResource(VisualElement.BackgroundColorProperty, "UiField");
        SemanticProperties.SetDescription(button, selected ? string.Format(selectedFormat ?? Common.SelectedItem, title) : title);
    }

    public static Border Segments(string[] choices, Func<string, bool> selected, Action<string> choose,
        double size = 15, List<Button>? buttons = null, string[]? labels = null)
    {
        var grid = Columns(Enumerable.Repeat(1d, choices.Length).ToArray());
        var selectedFormat = Common.SelectedItem;
        for (int i = 0; i < choices.Length; i++)
        {
            string value = choices[i];
            var button = Option(labels?[i] ?? value, () => choose(value), selected(value), size, selectedFormat: selectedFormat);
            buttons?.Add(button);
            Add(grid, button, 0, i);
            if (i == 0) continue;
            var divider = Line(2, true);
            divider.CornerRadius = 0;
            divider.HorizontalOptions = LayoutOptions.Start;
            divider.InputTransparent = true;
            Add(grid, divider, 0, i);
        }
        return Field(grid);
    }

    public static Border Choice(string value, string hint, Action<View, ImageButton> show, bool primary = false)
        => Choice(value, hint, show, out _, primary);

    public static Border Choice(string value, string hint, Action<View, ImageButton> show, out Label label, bool primary = false)
    {
        var grid = Columns(1, 0);
        grid.MinimumHeightRequest = 42;
        label = Text(value == "" ? hint : value, 16);
        if (value == "") label.SetDynamicResource(Label.TextColorProperty, "UiHint");
        label.Margin = new Thickness(8, 3, 0, 3);
        label.LineBreakMode = LineBreakMode.WordWrap;
        var arrow = Icon("action_dropdown.png", hint, 36, 8);
        arrow.HeightRequest = -1;
        Add(grid, label, 0, 0);
        Add(grid, arrow, 0, 1);
        var field = Field(grid, primary ? 3 : 2);
        var tap = new TapGestureRecognizer();
        tap.Tapped += (_, _) => show(field, arrow);
        label.GestureRecognizers.Add(tap);
        arrow.Clicked += (_, _) => show(field, arrow);
        SemanticProperties.SetHint(label, hint);
        return field;
    }

    public static Border AddButton(string description, Action click)
        => ActionButton(Common.Add, "action_add.png", description, click);

    public static Border ActionButton(string title, string source, string description, Action click)
    {
        var button = Option(title, click, size: 18, list: true);
        button.BackgroundColor = Colors.Transparent;
        button.Padding = new Thickness(44, 6, 12, 6);
        button.BorderWidth = 0;
        SemanticProperties.SetDescription(button, description);
        var grid = new Grid();
        grid.Children.Add(button);
        grid.Children.Add(new Image
        {
            Source = source, Aspect = Aspect.AspectFit, WidthRequest = 26, HeightRequest = 26,
            Margin = new Thickness(9, 0, 0, 0), InputTransparent = true,
            HorizontalOptions = LayoutOptions.Start, VerticalOptions = LayoutOptions.Center
        });
        var border = Field(grid, 2);
        border.HorizontalOptions = LayoutOptions.End;
        return border;
    }

    public static View Underlined(Microsoft.Maui.Controls.Editor editor)
    {
        editor.HandlerChanged += (_, _) =>
        {
#if ANDROID
            if (editor.Handler?.PlatformView is Android.Widget.EditText edit)
            {
                edit.Background = null;
                edit.SetPadding(0, 0, 0, 0);
            }
#elif WINDOWS
            if (editor.Handler?.PlatformView is Microsoft.UI.Xaml.Controls.TextBox edit)
            {
                edit.CornerRadius = new Microsoft.UI.Xaml.CornerRadius(0);
                edit.BorderThickness = new Microsoft.UI.Xaml.Thickness(0);
                edit.UseSystemFocusVisuals = false;
                var clear = new Microsoft.UI.Xaml.Media.SolidColorBrush(Microsoft.UI.Colors.Transparent);
                edit.BorderBrush = clear;
                foreach (string state in new[] { "", "PointerOver", "Focused", "Disabled" })
                    edit.Resources["TextControlBorderBrush" + state] = clear;
                edit.Resources["TextControlBorderThemeThickness"] = new Microsoft.UI.Xaml.Thickness(0);
                edit.Resources["TextControlBorderThemeThicknessFocused"] = new Microsoft.UI.Xaml.Thickness(0);
                edit.Padding = new Microsoft.UI.Xaml.Thickness(0);
                edit.Background = clear;
            }
#endif
        };
        var grid = new Grid
        {
            Padding = new Thickness(8, 8, 8, 6),
            RowDefinitions = { new RowDefinition(GridLength.Auto), new RowDefinition(new GridLength(1.5)) }
        };
        Add(grid, editor, 0, 0);
        var underline = Line(1.5);
        underline.CornerRadius = 0;
        Add(grid, underline, 1, 0);
        return Field(grid);
    }

    public static View Section(string title, string? summary, bool open, Action toggle,
        bool preview = false, double size = 16)
        => Section(title, summary, open, toggle, out _, preview, size);

    public static View Section(string title, string? summary, bool open, Action toggle, out Label? info,
        bool preview = false, double size = 16)
    {
        info = null;
        var header = preview || summary == null ? Columns(1, 0, 0) : Columns(0, 1, 0);
        var name = Text(title, size);
        name.FontAttributes = FontAttributes.Bold;
        Add(header, name, 0, preview ? 1 : 0);
        if (!preview && summary != null)
        {
            info = Text(summary, 14);
            info.HorizontalTextAlignment = TextAlignment.End;
            info.Margin = new Thickness(6, 0, 0, 0);
            Add(header, info, 0, 1);
        }
        var arrow = Icon("action_dropdown.png", string.Format(open ? Common.CollapseSection : Common.ExpandSection, title), 44, 12);
        arrow.Rotation = open ? 180 : 0;
        arrow.InputTransparent = true;
        Add(header, arrow, 0, 2);
        var tap = new TapGestureRecognizer();
        tap.Tapped += (_, _) => toggle();
        header.GestureRecognizers.Add(tap);
        header.BackgroundColor = Colors.Transparent;
        SemanticProperties.SetDescription(header, string.Format(open ? Common.ExpandedSection : Common.CollapsedSection, title));
        return header;
    }

    public static View Counter(string value, int min, int max, string hint, Action<string> change,
        Func<Entry, View, Task>? chooseDuration = null)
    {
        bool duration = chooseDuration != null;
        var input = Input(hint, 17);
        if (!duration) input.Keyboard = Keyboard.Numeric;
        SemanticProperties.SetHint(input, hint);
        input.HorizontalTextAlignment = TextAlignment.Center;
        input.Text = value;
        var minus = Icon("action_minus.png", Common.Decrease, 36);
        var plus = Icon("action_add.png", Common.Increase, 36);
        int Number()
        {
            if (!duration) return int.TryParse(input.Text, out var n) ? Math.Clamp(n, min, max) : min;
            string[] parts = (input.Text ?? "").Split(':');
            if (parts.Length != 2 || !int.TryParse(parts[0], out int minutes) ||
                !int.TryParse(parts[1], out int seconds)) return min;
            return Math.Clamp(Math.Clamp(minutes, 0, 99) * 60 + Math.Clamp(seconds, 0, 59), min, max);
        }
        string Format(int n) => duration ? $"{n / 60:00}:{n % 60:00}" : n.ToString();
        void Update()
        {
            minus.IsEnabled = Number() > min;
            plus.IsEnabled = Number() < max;
            change(Format(Number()));
        }
        minus.Clicked += (_, _) => input.Text = Format(Number() - 1);
        plus.Clicked += (_, _) => input.Text = Format(Number() + 1);
        input.TextChanged += (_, _) => Update();
        input.Unfocused += (_, _) => input.Text = Format(Number());
        Update();
        var grid = Columns(0, 0, 1);
        minus.HeightRequest = -1;
        Add(grid, minus, 0, 0);
        Add(grid, Separator(), 0, 1);
        View trailing = plus;
        if (chooseDuration != null)
        {
            var clock = Icon("action_clock.png", Common.SelectMinutesSeconds, 32, 6);
            clock.HeightRequest = plus.HeightRequest = -1;
            clock.Clicked += async (_, _) => await chooseDuration(input, clock);
            grid.SizeChanged += (_, _) =>
            {
                if (grid.Width <= 0) return;
                double width = Math.Clamp(Math.Floor((grid.Width - 76) / 3), 22, 36);
                minus.WidthRequest = plus.WidthRequest = width;
                clock.WidthRequest = Math.Min(width, 32);
                minus.Padding = plus.Padding = width < 30 ? 3 : 7;
                clock.Padding = width < 30 ? 3 : 6;
            };
            var buttons = Columns(0, 0, 0);
            Add(buttons, clock, 0, 0);
            Add(buttons, Separator(), 0, 1);
            Add(buttons, plus, 0, 2);
            trailing = buttons;
        }
        Add(grid, TextFieldGrid(input, trailing, 2), 0, 2);
        return Field(grid);
    }

    private static BoxView Separator()
    {
        var line = Line(2, true);
        line.CornerRadius = 0;
        line.InputTransparent = true;
        return line;
    }
}
