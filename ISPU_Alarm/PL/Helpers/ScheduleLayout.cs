using ISPU_Alarm.AppCore.Interfaces;
using ISPU_Alarm.PL.ViewModels;

namespace ISPU_Alarm.PL.Helpers;

internal sealed class ScheduleCell
{
    public List<CalendarBlock> Visible { get; } = [];
    public bool Joined { get; set; }
    public bool Dashed { get; set; }
    public bool Empty => Visible.Count == 0;
}

internal sealed class ScheduleLayout
{
    public ScheduleCell[,] Cells { get; }
    public Dictionary<CalendarBlock, (int Top, int Bottom)> Extents { get; } = [];
    public int[] Parts { get; }

    public ScheduleLayout(int days, int count, IReadOnlyList<CalendarBlock> blocks)
    {
        Parts = Enumerable.Repeat(1, count).ToArray();
        Cells = new ScheduleCell[days, count];
        for (int d = 0; d < days; d++)
        {
            var events = blocks.Where(b => b.Day == d).OrderBy(b => b.Layer).ThenBy(b => b.First).ToList();
            var rows = Enumerable.Range(0, count).Select(r => events.Where(b => b.First <= r && r <= b.Last)
                .GroupBy(b => b.Layer).FirstOrDefault()?.ToList() ?? []).ToList();
            for (int r = 0; r < count; r++)
            {
                var cell = Cells[d, r] = new();
                var active = rows[r];
                var lessons = active.Where(b => b.Item.Lesson != null).ToList();
                var front = lessons.Count > 0 ? lessons : active;
                cell.Visible.AddRange(lessons.Count > 0 ? lessons : active);
            }

            // при полном перекрытии внутри одного слоя оставляем доступ к обеим записям
            foreach (var b in events)
            {
                var visible = Enumerable.Range(b.First, b.Last - b.First + 1)
                    .Where(r => Cells[d, r].Visible.Contains(b)).ToList();
                if (visible.Count == 0)
                {
                    int r = rows.FindIndex(a => a.Contains(b));
                    if (r < 0) continue;
                    Cells[d, r].Visible.Add(b);
                    visible.Add(r);
                }
                Extents[b] = (visible[0], visible[^1]);
            }
            for (int r = 0; r < count; r++)
            {
                var cell = Cells[d, r];
                Parts[r] = Math.Max(Parts[r], cell.Visible.Count);
                if (r == 0 || !rows[r].Intersect(rows[r - 1]).Any()) continue;
                cell.Joined = true;
                cell.Dashed = !rows[r].SequenceEqual(rows[r - 1]);
            }
        }
    }

    public static NormLessonType Type(CalendarBlock b) => b.Item.Lesson?.Type ?? NormLessonType.OTHER;

    public static string Groups(IEnumerable<string> names)
    {
        string prefix = "";
        var result = new List<string>();
        foreach (var name in names.Distinct().Order())
        {
            int i = name.IndexOf('-');
            string course = i > 0 && int.TryParse(name[..i], out _) ? name[..(i + 1)] : "";
            result.Add(course.Length > 0 && course == prefix ? name[course.Length..] : name);
            prefix = course;
        }
        return string.Join(", ", result);
    }
}
