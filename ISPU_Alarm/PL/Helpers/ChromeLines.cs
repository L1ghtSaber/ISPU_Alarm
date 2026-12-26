using Microsoft.Maui.Graphics;

namespace ISPU_Alarm.PL.Helpers;

public sealed class ChromeLines : GraphicsView, IDrawable
{
    public static readonly BindableProperty LineColorProperty = BindableProperty.Create(
        nameof(LineColor), typeof(Color), typeof(ChromeLines), Colors.Black,
        propertyChanged: OnColorChanged);

    public static readonly BindableProperty SelectedColorProperty = BindableProperty.Create(
        nameof(SelectedColor), typeof(Color), typeof(ChromeLines), Colors.LightGray,
        propertyChanged: OnColorChanged);

    public Color LineColor
    {
        get => (Color)GetValue(LineColorProperty);
        set => SetValue(LineColorProperty, value);
    }

    public Color SelectedColor
    {
        get => (Color)GetValue(SelectedColorProperty);
        set => SetValue(SelectedColorProperty, value);
    }

    public bool IsFooter { get; set; }
    public int TabCount { get; set; } = 8;
    private int _selectedIndex = -1;

    public int SelectedIndex
    {
        get => _selectedIndex;
        set
        {
            if (_selectedIndex == value) return;
            _selectedIndex = value;
            Invalidate();
        }
    }

    public ChromeLines()
    {
        Drawable = this;
        InputTransparent = true;
        SizeChanged += (_, _) => Invalidate();
    }

    private static void OnColorChanged(BindableObject bindable, object oldValue, object newValue)
        => ((ChromeLines)bindable).Invalidate();

    public void Draw(ICanvas canvas, RectF dirtyRect)
    {
        float width = dirtyRect.Width;
        float height = dirtyRect.Height;
        if (width <= 24 || height <= 4) return;

        const float inset = 10;
        const float overflow = 4;
        const float horizontalStroke = 4;
        const float verticalStroke = 3;
        int tabCount = Math.Max(1, TabCount);

        float cellWidth = (width - 2 * inset) / tabCount;
        bool selected = IsFooter && SelectedIndex >= 0 && SelectedIndex < tabCount;

        float left = inset + cellWidth * SelectedIndex;
        float right = left + cellWidth;

        float y = IsFooter ? 6 : height - 2;
        float endY = IsFooter ? 13 : 2;

        if (selected)
        {
            canvas.FillColor = SelectedColor;
            canvas.FillRectangle(left, y, cellWidth, height - y);

            // вертикальные линии без закруглений и зазоров
            canvas.FillColor = LineColor;

            canvas.FillRectangle(
                left - verticalStroke / 2,
                y,
                verticalStroke,
                height - y);

            canvas.FillRectangle(
                right - verticalStroke / 2,
                y,
                verticalStroke,
                height - y);
        }

        // горизонтальный разделитель перекрывает стыки
        canvas.StrokeColor = LineColor;
        canvas.StrokeSize = horizontalStroke;
        canvas.StrokeLineCap = LineCap.Round;

        var path = new PathF();

        path.MoveTo(-overflow, endY);
        path.QuadTo(0, y, inset, y);
        path.LineTo(width - inset, y);
        path.QuadTo(width, y, width + overflow, endY);

        canvas.DrawPath(path);
    }
}
