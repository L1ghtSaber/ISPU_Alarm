using ISPU_Alarm.Resources.Strings;
using ISPU_Alarm.PL.ViewModels;
using ISPU_Alarm.AppCore.Enums;
using CanvasFont = Microsoft.Maui.Graphics.Font;
using ISPU_Alarm.PL.Helpers;

namespace ISPU_Alarm.PL.Controls;

#if ANDROID
using A = Android.Graphics;
using AndroidCanvas = Microsoft.Maui.Graphics.Platform.PlatformCanvas;
#endif

internal sealed partial class ScheduleBoard : GraphicsView, IDrawable
{
    private const float MinZoom = .65f, Button = 40, Stroke = 3;
    private const float Rail = 68 * MinZoom, Header = 42 * MinZoom, EmptyHeight = 62 * MinZoom;
    private const float Target = 30, IconSize = 19.15f;
    private const float ActionsHeight = Target;
    private float[] _spare = [], _textHeight = [];
    private bool[] _actions = [];
    private readonly string[] _days =
    [
        Schedule.Monday, Schedule.Tuesday, Schedule.Wednesday, Schedule.Thursday,
        Schedule.Friday, Schedule.Saturday, Schedule.Sunday
    ];
    private readonly string _timeHeader = Schedule.TimeHeader;
    private readonly string _lecture = LessonTypeLocalizer.ToAbbreviation(NormLessonType.LECTURE);
    private readonly string _seminar = LessonTypeLocalizer.ToAbbreviation(NormLessonType.SEMINAR);
    private readonly string _lab = LessonTypeLocalizer.ToAbbreviation(NormLessonType.LAB);
    private readonly string _credit = LessonTypeLocalizer.ToAbbreviation(NormLessonType.CREDIT);
    private readonly string _exam = LessonTypeLocalizer.ToAbbreviation(NormLessonType.EXAM);
    private readonly string _other = LessonTypeLocalizer.ToAbbreviation(NormLessonType.OTHER);
    private readonly ScheduleViewModel _model;
    private ScheduleLayout? _layout;
    private float _x, _y, _w = 190, _zoom = 1;
    private float[] _rowHeights = [];
    private float[] _offsets = [0];
    private int[] _parts = [];
    private bool _measure = true, _initial = true;
    private readonly List<(float X, float Y, int Day, int Row, EditorMode Mode, EditorRequest? Item)> _hits = new(96);
    private readonly Dictionary<CalendarBlock, List<Line>> _lines = [];

    private sealed record Line(
        string Text,
        float Size,
        float Height,
        bool Bold,
        bool Center,
        string? Prefix = null,
        float Indent = 0);

    private CanvasFont _font = CanvasFont.Default;
    private CanvasFont _bold = CanvasFont.DefaultBold;
    private CanvasFont _italic = new(CanvasFont.Default.Name, 400, FontStyleType.Italic);
#if ANDROID
    private A.Paint? _regularPaint;
    private A.Paint? _boldPaint;
    private A.Paint? _italicPaint;
#endif

    public event Action<EditorRequest>? Edit;
    public Func<bool>? DismissChoices { get; set; }

    public ScheduleBoard(ScheduleViewModel model)
    {
        _model = model;
        Drawable = this;
        SizeChanged += (_, _) =>
        {
            if (_layout != null && Math.Abs(_w - Math.Max(_model.IsPreview ? 1 : 158, ((float)Width - Rail) / _model.Days)) > 0.001f)
                _measure = true;
            ResetLabels();
            Invalidate();
        };
        AttachGestures();
        if (!model.IsPreview) Loaded += LoadIcons;
        Unloaded += ReleaseIcons;
#if ANDROID
        Unloaded += (_, _) => ReleaseText();
#endif
        SemanticProperties.SetDescription(this, Schedule.BoardDescription);
    }

    internal string Abbreviation(NormLessonType type) => type switch
    {
        NormLessonType.LECTURE => _lecture,
        NormLessonType.SEMINAR => _seminar,
        NormLessonType.LAB => _lab,
        NormLessonType.CREDIT => _credit,
        NormLessonType.EXAM => _exam,
        _ => _other
    };

    public void Refresh(bool reset)
    {
        ResetLabels();
        _layout = new(_model.Days, _model.Calendar.Rows.Count, _model.Blocks);
        PrepareMarks();
        _measure = true;
        _initial |= reset;
        _hits.Clear();
        _alarmHits.Clear();
        Invalidate();
    }

    private void Clamp()
    {
        _x = _model.IsPreview ? 0 : Math.Clamp(_x, 0, Math.Max(0, _model.Days * _w - Math.Max(0, (float)Width - Rail) / _zoom));
        _y = Math.Clamp(_y, 0, Math.Max(0, _offsets[^1] - Math.Max(0, (float)Height - Header) / _zoom));
    }

    public void Zoom(float factor) => ZoomAt(factor, (float)Width / 2, (float)Height / 2);

    private void ZoomAt(float factor, float x, float y)
    {
        if (_model.IsPreview) return;
        float old = _zoom;
        x = Math.Max(0, x - Rail);
        y = Math.Max(0, y - Header);
        float position = _y + y / old;
        _zoom = Math.Clamp(old * factor, MinZoom, 2.5f);
        if (Math.Abs(_zoom - old) < 0.001f) return;
        _x += x / old - x / _zoom;
        Reflow(position, y / _zoom);
        Clamp();
        _hits.Clear();
        _alarmHits.Clear();
        Invalidate();
    }

    private void Reflow(float position, float distance)
    {
        // сохраняем под пальцами ту же долю строки, даже если соседние строки не масштабируются
        var old = _offsets;
        if (_spare.Length != _parts.Length + 1) _spare = new float[_parts.Length + 1];
        _offsets = _spare;
        _spare = old;
        for (int r = 0; r < _parts.Length; r++)
        {
            float part = _rowHeights[r];
            if (_actions[r]) part = Math.Max(part, _textHeight[r] + (ActionsHeight + 4) / _zoom);
            float height = _parts[r] == 0 ? EmptyHeight / _zoom : part * _parts[r];
            _offsets[r + 1] = _offsets[r] + height;
            if (r + 1 < old.Length && position >= old[r] && position < old[r + 1])
                _y = _offsets[r] + (position - old[r]) / (old[r + 1] - old[r]) * height - distance;
        }
    }

    private void MeasureBoard(ICanvas canvas)
    {
        if (_layout == null) return;
        _measure = false;
        float oldWidth = _w;
        _w = Math.Max(_model.IsPreview ? 1 : 158, ((float)Width - Rail) / _model.Days);
        _rowHeights = new float[_model.Calendar.Rows.Count];
        _textHeight = new float[_rowHeights.Length];
        _actions = new bool[_rowHeights.Length];
        _lines.Clear();
#if ANDROID
        using var measure = new Android.Graphics.Paint(Android.Graphics.PaintFlags.AntiAlias);
        var fonts = Handler?.MauiContext?.Services.GetService(typeof(Microsoft.Maui.IFontManager))
            as Microsoft.Maui.IFontManager;
#endif
        foreach (var b in _layout.Extents.Keys)
        {
            var lines = _lines[b] = [];

            void Wrap(string text, float size, bool bold = false, bool center = false, string? prefix = null)
            {
                if (string.IsNullOrWhiteSpace(text)) return;
                var font = prefix != null ? _italic : bold ? _bold : _font;
                float indent = string.IsNullOrEmpty(prefix) ? 0 : canvas.GetStringSize(prefix, _font, size).Width + 4;
                float step = Math.Max(size + 5, MathF.Ceiling(canvas.GetStringSize("Йру", font, size).Height) + 1);
#if ANDROID
                // измеряем полную строку без ограничения шириной холста
                var face = Microsoft.Maui.Font.OfSize(font.Name, size,
                    bold ? Microsoft.Maui.FontWeight.Bold : Microsoft.Maui.FontWeight.Regular,
                    prefix != null ? Microsoft.Maui.FontSlant.Italic : Microsoft.Maui.FontSlant.Default);
                measure.SetTypeface(fonts?.GetTypeface(face));
                measure.TextSize = size * 4;
                step = Math.Max(step, MathF.Ceiling((measure.Descent() - measure.Ascent()) / 4) + 1);
#endif
                bool Fits(string value)
                {
                    float width = canvas.GetStringSize(value, font, size).Width;
#if ANDROID
                    width = Math.Max(width, measure.MeasureText(value) / 4);
#endif
                    return width + indent <= _w - 19;
                }

                void Append(string value)
                {
                    lines.Add(new(value, size, step, bold, center, prefix, indent));
                    if (prefix != null) prefix = "";
                    indent = 0;
                }

                // явные переводы строки и длинные слова обрабатываются до отрисовки
                foreach (var paragraph in text.ReplaceLineEndings("\n").Split('\n'))
                {
                    string line = "";
                    foreach (var word in paragraph.Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries))
                    {
                        string next = line.Length == 0 ? word : line + " " + word;
                        if (Fits(next))
                        {
                            line = next;
                            continue;
                        }

                        if (line.Length > 0) Append(line);
                        if (Fits(word))
                        {
                            line = word;
                            continue;
                        }

                        line = "";
                        var elements = System.Globalization.StringInfo.GetTextElementEnumerator(word);
                        while (elements.MoveNext())
                        {
                            string element = elements.GetTextElement();
                            if (line.Length > 0 && !Fits(line + element))
                            {
                                Append(line);
                                line = "";
                            }

                            line += element;
                        }
                    }

                    if (line.Length > 0) Append(line);
                }
            }

            if (b.Item.Lesson is { } lesson)
            {
                Wrap(Abbreviation(lesson.Type), 11);

                string note = lesson.Note.Trim();
                if (note.Length > 0)
                {
                    if (!note.StartsWith('(') || !note.EndsWith(')')) note = $"({note})";
                    Wrap(note, 11, prefix: "");
                }

                Wrap(lesson.IsRecognized ? lesson.Subject : lesson.SourceText, 13, true);
                if (_model.IsPreview && b.First == b.Last &&
                    b.Item.End - b.Item.Start > _model.Calendar.Rows[b.First].End - _model.Calendar.Rows[b.First].Start)
                    Wrap($"{b.Item.Start:HH:mm} - {b.Item.End:HH:mm}", 14, true);
                if (lesson.IsRecognized)
                {
                    Wrap(b.Item.IsTeacher ? ScheduleLayout.Groups(lesson.Groups) : string.Join(", ", lesson.Teachers),
                        12);
                    Wrap(lesson.Room, 12);
                }
            }
            else if (b.Item.Personal is { } personal)
            {
                Wrap(personal.Title, 14, true);
                Wrap($"{personal.Start:HH:mm} - {personal.End:HH:mm}", 17, true, true);
            }

            var extent = _layout.Extents[b];

            float buttons = !_model.IsPreview && extent.Top == extent.Bottom ? Button : 0;

            float content = lines.Sum(l => l.Height) + 14;
            _actions[extent.Bottom] = !_model.IsPreview;
            _textHeight[extent.Top] = Math.Max(_textHeight[extent.Top], content);
            float height = content + buttons;

            _rowHeights[extent.Top] = Math.Max(_rowHeights[extent.Top], height);
        }

        for (int r = 0; r < _rowHeights.Length; r++)
            _rowHeights[r] = MathF.Ceiling(Math.Max(62, _rowHeights[r]));
        _parts = new int[_model.Calendar.Rows.Count];
        for (int r = 0; r < _parts.Length; r++)
            if (Enumerable.Range(0, _model.Days).Any(d => !_layout.Cells[d, r].Empty))
                _parts[r] = _layout.Parts[r];
        _x *= _w / oldWidth;
        Reflow(_y, 0);
        if (_initial)
        {
            _initial = false;
            _y = _model.IsPreview ? 0 : _offsets[Math.Min(4, _parts.Length - 1)];
            _x = 0;
        }
    }

    private Color _ink = Colors.Black, _paper = Colors.White, _field = Colors.LightGray;

    public void Draw(ICanvas canvas, RectF dirtyRect) => DrawAt(canvas, DateTime.Now);

    private void DrawAt(ICanvas canvas, DateTime now)
    {
        _hits.Clear();
        _alarmHits.Clear();
        if (_model.Busy || _layout == null || _model.Calendar.Rows.Count == 0 || Width <= 0 || Height <= 0) return;
        var resources = Application.Current?.Resources;

        Color Read(string key, Color fallback) => resources != null && resources.TryGetValue(key, out var value)
                                                                    && value is Color c
            ? c
            : fallback;

        var ink = Read("UiForeground", Colors.Black);
        if (!_ink.Equals(ink)) ResetLabels();
        _ink = ink;
        _paper = Read("UiBackground", Colors.White);
        _field = Read("UiField", Colors.LightGray);
        if (_measure)
        {
            if (resources != null && resources.TryGetValue("UiFont", out var family) && family is string name)
            {
                _font = new CanvasFont(name);
                _bold = new CanvasFont(name, 700);
                _italic = new CanvasFont(name, 400, FontStyleType.Italic);
            }

            MeasureBoard(canvas);
        }

#if ANDROID
        PrepareText();
#endif

        PrepareLabels();
        Clamp();
        canvas.SaveState();
        float width = (float) Width, height = (float) Height;
        Color accent = resources != null && resources.TryGetValue("UiStroke", out var stroke) && stroke is SolidColorBrush brush
            ? brush.Color
            : _ink;
        var today = DateOnly.FromDateTime(now.AddHours(-4));
        var time = now - today.ToDateTime(TimeOnly.MinValue);
        int current = today.DayNumber - _model.Start.DayNumber;
        float X(int d) => Rail + (d * _w - _x) * _zoom;
        float Y(int r) => Header + (_offsets[r] - _y) * _zoom;

        void Box(float x, float y, float w, float h, Color color)
        {
            canvas.FillColor = color;
            canvas.FillRectangle(x, y, w, h);
        }

        Box(0, 0, width, height, _paper);
        int first = 0, last = _model.Days - 1;
        while (first <= last && X(first + 1) <= Rail) first++;
        while (last >= first && X(last) >= width) last--;
        float gridBottom = Y(_parts.Length);
        if (first <= last && gridBottom > Header)
        {
            canvas.FillColor = _grid;
            for (int d = first; d <= last; d++)
                canvas.FillRectangle(X(d + 1) - 1, Header, 1, gridBottom - Header);
            for (int r = 0; r < _parts.Length; r++)
            {
                float bottom = Y(r + 1);
                if (bottom <= Header || Y(r) >= height) continue;
                int start = first;
                canvas.FillColor = _grid;
                for (int d = first; d <= last; d++)
                {
                    if (!Continues(d, r)) continue;
                    if (d > start) canvas.FillRectangle(X(start), bottom - 1, X(d) - X(start), 1);
                    start = d + 1;
                }

                if (start <= last) canvas.FillRectangle(X(start), bottom - 1, X(last + 1) - X(start), 1);
                for (int d = first; d <= last; d++) PaintCell(canvas, d, r, X(d), Y(r));
            }
        }

        PaintMarks(canvas, first, last, height, accent);

        // шапка и шкала времени рисуются в координатах экрана
        Box(0, 0, Rail, height, _field);
        int active = -1;
        for (int r = 0; r < _parts.Length; r++)
        {
            float top = Y(r), bottom = Y(r + 1);
            if (bottom <= Header || top >= height) continue;
            var row = _model.Calendar.Rows[r];
            var start = r == 0 ? row.Start : _model.Calendar.Rows[r - 1].End;
            if (time >= start && time < row.End) active = r;
            float mid = (top + bottom) / 2;
            DrawLabel(canvas, _times[r], Rail / 2, mid);
            Box(0, bottom - 1, Rail, 1, _grid);
        }

        Box(0, 0, width, Header, _field);
        for (int d = 0; d < _model.Days; d++)
        {
            if (X(d + 1) <= Rail || X(d) >= width) continue;
            DrawLabel(canvas, _dates[d], X(d) + _w * _zoom / 2, Header / 2);
            Box(X(d + 1) - 1, 0, 1, Header, _grid);
        }

        Box(0, 0, Rail, Header, _field);
        DrawLabel(canvas, _caption!, Rail / 2, Header / 2);
        Box(0, Header - 1, width, 1, _divider);
        Box(Rail - 1, 0, 1, height, _divider);
        if (!_model.IsPreview && current >= 0 && current < _model.Days && width > Rail && height > Header)
        {
            float left = X(current), right = X(current + 1);
            float end = Math.Min(height, Y(_parts.Length));

            // Win2D не поддерживает повторное отсечение в одном состоянии холста
            void Highlight(float x1, float y1, float x2, float y2)
            {
                x1 = Math.Max(Rail, x1);
                x2 = Math.Min(width, x2);
                y2 = Math.Min(end, y2);
                if (x2 > x1 && y2 > y1) Box(x1, y1, x2 - x1, y2 - y1, accent);
            }

            Highlight(left, 0, left + Stroke, end);
            Highlight(right - Stroke, 0, right, end);
            if (active >= 0)
            {
                float top = Y(active), bottom = Y(active + 1);
                Highlight(left, Math.Max(Header, top), right, top + Stroke);
                Highlight(left, Math.Max(Header, bottom - Stroke), right, bottom);
            }
        }

        float total = _w * _model.Days * _zoom, available = Math.Max(1, width - Rail);
        if (total > available)
            Box(Rail + available * _x * _zoom / total, height - 4, available * available / total, 3,
                _scroll);
        total = _offsets[^1] * _zoom;
        available = Math.Max(1, height - Header);
        if (total > available)
            Box(width - 4, Header + available * _y * _zoom / total, 3, available * available / total,
                _scroll);
        
        // const float border = 2;
        // const float radius = 6;
        // canvas.StrokeColor = accent;
        // canvas.StrokeSize = border;
        // canvas.DrawRoundedRectangle(
        //     border / 2,
        //     border / 2,
        //     width - border,
        //     height - border,
        //     radius);
        
        canvas.RestoreState();
    }

    private bool Continues(int day, int row) =>
        row + 1 < _parts.Length && _layout!.Cells[day, row + 1].Joined;

    private void PaintCell(ICanvas canvas, int day, int row, float x, float y)
    {
        var layout = _layout!;
        float width = _w * _zoom;
        float rowHeight = (_offsets[row + 1] - _offsets[row]) * _zoom;
        var cell = layout.Cells[day, row];
        bool continues = Continues(day, row);
        if (cell.Empty)
        {
            if (!_model.IsPreview) Icon(canvas, x + width - Target, y + rowHeight - Target, day, row, EditorMode.CREATE, null, _ink);
            return;
        }

        void Dash(float top, Color color)
        {
            canvas.FillColor = color;
            for (float i = 2; i < width - 6; i += 12) canvas.FillRectangle(x + i, top, 6, 2);
        }

        int parts = cell.Visible.Count;

        for (int i = 0; i < parts; i++)
        {
            var b = cell.Visible[i];

            var color = LessonTypeColorizer.ToColor(
                ScheduleLayout.Type(b));

            bool light = .299 * color.Red
                + .587 * color.Green
                + .114 * color.Blue > .5;

            var ink = light ? Colors.Black : Colors.White;
            float top = y + i * rowHeight / parts, bottom = top + rowHeight / parts;
            float a = top + (i == 0 && !cell.Joined ? 2 : 0);
            float z = bottom - (i == parts - 1 && !continues ? 3 : 0);
            canvas.SaveState();
            canvas.Alpha = b.Layer switch { 0 => 1f, 1 => .5f, _ => .25f };
            canvas.FillColor = color;
            // if (!cell.Joined && !continues && parts == 1)
            //     canvas.FillRoundedRectangle(x + 2, a, width - 5, z - a, 4);
            // else canvas.FillRectangle(x + 2, a, width - 5, z - a);
            canvas.FillRectangle(x + 2, a, width - 5, z - a);
            if (i > 0 || cell.Dashed) Dash(top, ink);
            var extent = layout.Extents[b];
            if (row == extent.Top)
            {
                float t = top + 6 * _zoom;
                var lines = _lines[b];
                bool centered = false;

#if ANDROID
                var scaling = canvas as Microsoft.Maui.Graphics.ScalingCanvas;

                var native = scaling != null
                    ? (scaling.Wrapped as AndroidCanvas)?.Canvas
                    : (canvas as AndroidCanvas)?.Canvas;

                float density = scaling?.GetScale() ?? 1f;

                var textColor = light ? A.Color.Black : A.Color.White;

                int alpha = b.Layer switch
                {
                    0 => 255,
                    1 => 128,
                    _ => 64
                };
#endif

                for (int j = 0; j < lines.Count; j++)
                {
                    var line = lines[j];

                    if (line.Center && !centered && row == extent.Bottom)
                    {
                        float remaining = 0;

                        for (int k = j; k < lines.Count; k++)
                            remaining += lines[k].Height;

                        t = Math.Max(t,
                            (t + bottom - (_model.IsPreview ? 0 : ActionsHeight) - remaining * _zoom) / 2);

                        centered = true;
                    }

                    float band = line.Height * _zoom;
                    float lineTop = t;
                    t += band;

                    if (t <= Header) continue;
                    if (lineTop >= Height) break;

                    float size = line.Size * _zoom;
                    float textX = line.Center
                        ? x + width / 2
                        : x + (8 + line.Indent) * _zoom;

#if ANDROID
                    var paint = line.Prefix != null
                        ? _italicPaint
                        : line.Bold
                            ? _boldPaint
                            : _regularPaint;

                    if (native != null && paint != null)
                    {
                        paint.TextSize = size * density;
                        paint.Color = textColor;
                        paint.Alpha = alpha;

                        paint.TextAlign = line.Center
                            ? A.Paint.Align.Center
                            : A.Paint.Align.Left;

                        float baseline = (lineTop + band / 2) * density
                                         - (paint.Ascent() + paint.Descent()) / 2;

                        if (line.Indent > 0 && _regularPaint != null)
                        {
                            _regularPaint.TextSize = size * density;
                            _regularPaint.Color = textColor;
                            _regularPaint.Alpha = alpha;
                            _regularPaint.TextAlign = A.Paint.Align.Left;

                            native.DrawText(
                                line.Prefix!,
                                (x + 8 * _zoom) * density,
                                baseline,
                                _regularPaint);
                        }

                        native.DrawText(
                            line.Text,
                            textX * density,
                            baseline,
                            paint);

                        continue;
                    }
#endif
                    
                    canvas.FontColor = ink;
                    canvas.FontSize = size;

                    float fallbackBaseline = lineTop + (line.Size + 1) * _zoom;

                    if (line.Indent > 0)
                    {
                        canvas.Font = _font;

                        canvas.DrawString(line.Prefix!,
                            x + 8 * _zoom, fallbackBaseline,
                            HorizontalAlignment.Left);
                    }

                    canvas.Font = line.Prefix != null
                        ? _italic
                        : line.Bold
                            ? _bold
                            : _font;

#if ANDROID
                    float inset = (8 + line.Indent) * _zoom;

                    canvas.DrawString(
                        line.Text,
                        x + inset,
                        lineTop,
                        width - inset - (line.Center ? inset : 5 * _zoom),
                        band,
                        line.Center ? HorizontalAlignment.Center : HorizontalAlignment.Left,
                        VerticalAlignment.Center,
                        TextFlow.ClipBounds);
#else
canvas.DrawString(line.Text, textX, fallbackBaseline,
    line.Center ? HorizontalAlignment.Center : HorizontalAlignment.Left);
#endif
                }
            }

            if (!_model.IsPreview && row == extent.Bottom)
            {
                float inset = (EmptyHeight - Target) / 2;
                float buttonY = bottom - Target - 3;

                Icon(canvas, x + inset, buttonY, day, row, EditorMode.DELETE, b.Item, ink);
                Icon(canvas, x + (width - Target) / 2, buttonY, day, row, EditorMode.CREATE, null, ink);
                Icon(canvas, x + width - Target - inset, buttonY, day, row, b.Item.Mode, b.Item, ink);
            }

            canvas.RestoreState();
        }
    }

    private void Icon(ICanvas c, float x, float y, int day, int row, EditorMode mode, EditorRequest? item, Color color)
    {
        if (x + Target <= Rail || y + Target <= Header || x >= Width || y >= Height) return;
        _hits.Add((x, y, day, row, mode, item));
        if (_icons.TryGetValue(mode, out var icon))
        {
            c.DrawImage(icon.Image, x + (Target - icon.Width) / 2, y + (Target - icon.Height) / 2,
                icon.Width, icon.Height);
            return;
        }

        // действия доступные до загрузки ресурсов
        c.Font = _bold;
        c.FontColor = color;
        c.FontSize = IconSize;
        string symbol = mode switch { EditorMode.CREATE => "+", EditorMode.UPDATE => "✎", _ => "×" };
        c.DrawString(symbol, x + Target / 2, y + Target * .68f, HorizontalAlignment.Center);
    }

#if ANDROID
    private void PrepareText()
    {
        if (_regularPaint != null) return;

        var fonts = Handler?.MauiContext?.Services
                .GetService(typeof(Microsoft.Maui.IFontManager))
            as Microsoft.Maui.IFontManager;

        if (fonts == null) return;

        A.Paint Create(Microsoft.Maui.FontWeight weight,
            Microsoft.Maui.FontSlant slant)
        {
            var paint = new A.Paint(A.PaintFlags.AntiAlias);
            var font = Microsoft.Maui.Font.OfSize(_font.Name, 12, weight, slant);

            paint.SetTypeface(fonts.GetTypeface(font));

            return paint;
        }

        _regularPaint = Create(
            Microsoft.Maui.FontWeight.Regular,
            Microsoft.Maui.FontSlant.Default);

        _boldPaint = Create(
            Microsoft.Maui.FontWeight.Bold,
            Microsoft.Maui.FontSlant.Default);

        _italicPaint = Create(
            Microsoft.Maui.FontWeight.Regular,
            Microsoft.Maui.FontSlant.Italic);
    }

    private void ReleaseText()
    {
        _regularPaint?.Dispose();
        _boldPaint?.Dispose();
        _italicPaint?.Dispose();

        _regularPaint = null;
        _boldPaint = null;
        _italicPaint = null;
    }
#endif
}
