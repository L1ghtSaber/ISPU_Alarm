using ISPU_Alarm.PL.ViewModels;

namespace ISPU_Alarm.PL.Controls;

internal sealed partial class ScheduleBoard
{
    private static readonly Color AlarmColor = Color.FromArgb("#4a0e17").WithAlpha(.5f);
    private readonly List<(float Left, float Right, float Center, float Radius, EditorRequest Item)> _alarmHits = [];
    private readonly List<(int Day, int First, int Last, int Part, int Count, bool Delete)> _marks = [];

    private void PrepareMarks()
    {
        _marks.Clear();
        var layout = _layout!;
        for (int d = 0; d < _model.Days; d++)
        for (int r = 0; r < _model.Calendar.Rows.Count; r++)
        {
            var items = layout.Cells[d, r].Visible;
            for (int i = 0; i < items.Count; i++)
            {
                var block = items[i];
                bool delete = _model.IsPreview && block.Item.Mode == EditorMode.DELETE;
                if (!delete && !block.Item.Cancelled) continue;

                // объединяем только непрерывную видимую часть записи
                bool Single(int row) => layout.Cells[d, row].Visible is { Count: 1 } list &&
                    ReferenceEquals(list[0], block);
                int last = r;
                if (items.Count == 1)
                {
                    if (r > 0 && Single(r - 1)) continue;
                    while (last < block.Last && Single(last + 1)) last++;
                }
                _marks.Add((d, r, last, i, items.Count, delete));
            }
        }
    }

    private void PaintMarks(ICanvas canvas, int first, int last, float height, Color accent)
    {
        if (first > last || _model.Alarms.Count == 0 && _marks.Count == 0) return;
        float X(int day) => Rail + (day * _w - _x) * _zoom;
        float Y(int row) => Header + (_offsets[row] - _y) * _zoom;
        canvas.SaveState();
        canvas.StrokeSize = Stroke;
        canvas.StrokeColor = accent;
        canvas.FillColor = AlarmColor;

        void Cross(float left, float top, float right, float bottom)
        {
            canvas.DrawLine(left, top, right, bottom);
            canvas.DrawLine(left, bottom, right, top);
        }

        foreach (var alarm in _model.Alarms)
        {
            if (alarm.Day < first) continue;
            if (alarm.Day > last) break;
            float top = Y(alarm.Row), bottom = Y(alarm.Row + 1);
            if (bottom <= Header || top >= height) continue;
            float left = X(alarm.Day), right = X(alarm.Day + 1) - 1;
            float width = right - left;
            if (width <= 0) continue;
            bool delete = _model.IsPreview && alarm.Item.Mode == EditorMode.DELETE;
            float inset = delete ? 2.5f * Stroke : Stroke;
            float center = Math.Clamp(top + (bottom - top) * alarm.Fraction,
                top + 1 + inset, bottom - 1 - inset);
            if (alarm.Item.Cancelled)
            {
                //const float dash = 6;
                const float dash = Stroke * 4;
                for (float x = left; x < right; x += 2 * dash)
                    canvas.FillRectangle(x, center - Stroke, Math.Min(dash, right - x), 2 * Stroke);
            }
            else canvas.FillRectangle(left, center - Stroke, width, 2 * Stroke);

            if (delete)
                Cross(left + width / 4, center - 2 * Stroke, right - width / 4, center + 2 * Stroke);
            if (!_model.IsPreview && center + Stroke > Header && center - Stroke < height)
                _alarmHits.Add((left, right, center, Math.Min(10, (bottom - top) / 4), alarm.Item));
        }

        foreach (var mark in _marks)
        {
            if (mark.Day < first) continue;
            if (mark.Day > last) break;
            float top = Y(mark.First), bottom = Y(mark.Last + 1);
            if (bottom <= Header || top >= height) continue;
            float part = (bottom - top) / mark.Count;
            top += part * mark.Part;
            bottom = top + part - 1 - Stroke / 2;
            top += Stroke / 2;
            float left = X(mark.Day) + Stroke / 2, right = X(mark.Day + 1) - 1 - Stroke / 2;
            if (mark.Delete) Cross(left, top, right, bottom);
            else
            {
                float midX = (left + right) / 2, midY = (top + bottom) / 2;
                canvas.DrawLine(left, midY, midX, top);
                canvas.DrawLine(left, bottom, right, top);
                canvas.DrawLine(midX, bottom, right, midY);
            }
        }
        canvas.RestoreState();
    }
}
