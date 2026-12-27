using BoardImage = Microsoft.Maui.Graphics.IImage;
#if ANDROID
using A = Android.Graphics;
#endif

namespace ISPU_Alarm.PL.Controls;

internal sealed partial class ScheduleBoard
{
    private readonly record struct LabelLine(string Text, float Top, float Size, bool Bold = false);

    private sealed class BoardLabel(float width, float height, params LabelLine[] lines)
    {
        public float Width { get; } = width;
        public float Height { get; } = height;
        public LabelLine[] Lines { get; } = lines;
        public BoardImage? Image { get; set; }
    }

    private BoardLabel[] _times = [], _dates = [];
    private BoardLabel? _caption;
    private Color _grid = Colors.Transparent, _divider = Colors.Transparent, _scroll = Colors.Transparent;

    internal void ResetLabels()
    {
        foreach (var label in _times) label.Image?.Dispose();
        foreach (var label in _dates) label.Image?.Dispose();
        _caption?.Image?.Dispose();
        _times = [];
        _dates = [];
        _caption = null;
    }

    private void PrepareLabels()
    {
        if (_caption != null) return;
        _grid = _ink.WithAlpha(.23f);
        _divider = _ink.WithAlpha(.35f);
        _scroll = _ink.WithAlpha(.45f);
        _times = new BoardLabel[_parts.Length];
        for (int r = 0; r < _times.Length; r++)
        {
            var row = _model.Calendar.Rows[r];
            _times[r] = new(Rail, EmptyHeight,
                new LabelLine(row.Number?.ToString() ?? "\u2013", 1, 15, true),
                new LabelLine(row.Start.ToString(@"hh\:mm"), 24, 12),
                new LabelLine(row.End.ToString(@"hh\:mm"), 42, 12));
        }
        _dates = new BoardLabel[_model.Days];
        for (int d = 0; d < _dates.Length; d++)
        {
            var date = _model.Start.AddDays(d);
            _dates[d] = new(Rail, Header,
                new LabelLine(_days[((int)date.DayOfWeek + 6) % 7], 2, 14, true),
                new LabelLine(date.ToString("dd.MM"), 21, 11));
        }
        _caption = new(Rail, Header, new LabelLine(_timeHeader, 10, 13, true));
#if ANDROID
        try
        {
            var context = Handler?.MauiContext;
            if (context?.Services.GetService(typeof(Microsoft.Maui.IFontManager)) is not Microsoft.Maui.IFontManager fonts)
                return;
            float density = (float)DeviceDisplay.Current.MainDisplayInfo.Density;
            var regular = fonts.GetTypeface(Microsoft.Maui.Font.OfSize(_font.Name, 12));
            var bold = fonts.GetTypeface(Microsoft.Maui.Font.OfSize(_font.Name, 12, Microsoft.Maui.FontWeight.Bold));
            using var paint = new A.Paint(A.PaintFlags.AntiAlias)
            {
                TextAlign = A.Paint.Align.Center,
                Color = A.Color.Argb((int)(_ink.Alpha * 255), (int)(_ink.Red * 255),
                    (int)(_ink.Green * 255), (int)(_ink.Blue * 255))
            };
            using var stream = new MemoryStream();
            void Render(BoardLabel label)
            {
                int width = (int)Math.Ceiling(label.Width * density);
                int height = (int)Math.Ceiling(label.Height * density);
                using var bitmap = A.Bitmap.CreateBitmap(width, height, A.Bitmap.Config.Argb8888!);
                if (bitmap == null) return;
                using var target = new A.Canvas(bitmap);
                foreach (var line in label.Lines)
                {
                    paint.SetTypeface(line.Bold ? bold : regular);
                    paint.TextSize = line.Size * MinZoom * density;
                    float mid = (line.Top + (line.Size + 6) / 2) * MinZoom * density;
                    float baseline = mid - (paint.Ascent() + paint.Descent()) / 2;
                    target.DrawText(line.Text, width / 2f, baseline, paint);
                }
                stream.SetLength(0);
                if (!bitmap.Compress(A.Bitmap.CompressFormat.Png!, 100, stream)) return;
                stream.Position = 0;
                label.Image = Microsoft.Maui.Graphics.Platform.PlatformImage.FromStream(stream);
            }
            foreach (var label in _times) Render(label);
            foreach (var label in _dates) Render(label);
            Render(_caption);
        }
        catch (Exception ex)
        {
            System.Diagnostics.Debug.WriteLine($"Не удалось подготовить подписи расписания: {ex.Message}");
        }
#endif
    }

    private void DrawLabel(ICanvas canvas, BoardLabel label, float center, float mid)
    {
        float x = center - label.Width / 2, y = mid - label.Height / 2;
        if (label.Image is { } image)
        {
            canvas.DrawImage(image, x, y, label.Width, label.Height);
            return;
        }
        canvas.FontColor = _ink;
        foreach (var line in label.Lines)
        {
            canvas.Font = line.Bold ? _bold : _font;
            canvas.FontSize = line.Size * MinZoom;
            canvas.DrawString(line.Text, x, y + line.Top * MinZoom, label.Width, (line.Size + 6) * MinZoom,
                HorizontalAlignment.Center, VerticalAlignment.Center);
        }
    }
}
