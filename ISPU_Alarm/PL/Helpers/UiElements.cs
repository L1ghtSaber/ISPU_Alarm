using Microsoft.Maui.Controls.Shapes;

namespace ISPU_Alarm.PL.Helpers;

internal static class UiElements
{
    public static Label Text(string text, double size, bool italic = false)
    {
        var label = new Label { Text = text, FontSize = size, VerticalTextAlignment = TextAlignment.Center,
            FontAttributes = italic ? FontAttributes.Italic : FontAttributes.None, LineBreakMode = LineBreakMode.WordWrap };
        label.SetDynamicResource(Label.TextColorProperty, "UiForeground");
        label.SetDynamicResource(Label.FontFamilyProperty, "UiFont");
        return label;
    }

    public static BoxView Line(double size, bool vertical = false)
    {
        var line = new BoxView { CornerRadius = size / 2 };
        if (vertical) line.WidthRequest = size;
        else line.HeightRequest = size;
        line.SetDynamicResource(VisualElement.BackgroundColorProperty, "UiForeground");
        return line;
    }

    public static Border Field(View content, double thickness = 2)
    {
        var border = new Border { StrokeThickness = thickness, StrokeShape = new RoundRectangle { CornerRadius = 6 },
            Padding = 0, Content = content };
        border.SetDynamicResource(VisualElement.BackgroundColorProperty, "UiField");
        // для Stroke используется кисть, а не цвет
        border.SetDynamicResource(Border.StrokeProperty, "UiStroke");
        return border;
    }

    public static ImageButton Icon(string source, string description, double size, double padding = 7)
    {
        var button = new ImageButton { Source = source, BackgroundColor = Colors.Transparent,
            BorderWidth = 0, CornerRadius = 0, Padding = padding, HeightRequest = size, WidthRequest = size,
            MinimumWidthRequest = 0, MinimumHeightRequest = 0, Aspect = Aspect.AspectFit };
        SemanticProperties.SetDescription(button, description);
        ToolTipProperties.SetText(button, description);
        return button;
    }

    public static Entry Input(string placeholder, double size = 16)
    {
        var entry = new QuestionnaireEntry { Placeholder = placeholder, FontSize = size, BackgroundColor = Colors.Transparent,
            MinimumHeightRequest = 40, MinimumWidthRequest = 0, Margin = new Thickness(6, 0, 0, 0) };
        entry.SetDynamicResource(Entry.TextColorProperty, "UiForeground");
        entry.SetDynamicResource(Entry.PlaceholderColorProperty, "UiHint");
        entry.SetDynamicResource(Entry.FontFamilyProperty, "UiFont");
        return entry;
    }

    public static Grid TextFieldGrid(Entry entry, View button, double separatorThickness = 2)
    {
        var grid = new Grid
        {
            ColumnDefinitions = { new ColumnDefinition(GridLength.Star),
                new ColumnDefinition(new GridLength(separatorThickness)), new ColumnDefinition(GridLength.Auto) },
            MinimumHeightRequest = 44
        };
        var input = new Grid
        {
            RowDefinitions = { new RowDefinition(GridLength.Star) },
            Padding = new Thickness(8, 0, 8, 6)
        };
        entry.Margin = 0;
        entry.MinimumHeightRequest = 34;
        entry.VerticalOptions = LayoutOptions.Fill;
        var separator = Line(separatorThickness, true);
        separator.CornerRadius = 0;
        separator.InputTransparent = true;
        button.VerticalOptions = LayoutOptions.Fill;
        button.HeightRequest = -1;
        Add(input, entry, 0, 0);
#if !WINDOWS
        input.RowDefinitions.Add(new RowDefinition(new GridLength(1.5)));
        var underline = Line(1.5);
        underline.InputTransparent = true;
        Add(input, underline, 1, 0);
#endif
        Add(grid, input, 0, 0);
        Add(grid, separator, 0, 1);
        Add(grid, button, 0, 2);
        return grid;
    }

    public static void Add(Grid grid, View view, int row, int column, int rowSpan = 1)
    {
        Grid.SetRow(view, row);
        Grid.SetColumn(view, column);
        Grid.SetRowSpan(view, rowSpan);
        grid.Children.Add(view);
    }
}
