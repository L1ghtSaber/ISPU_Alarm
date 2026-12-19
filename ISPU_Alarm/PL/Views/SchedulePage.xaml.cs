using ISPU_Alarm.AppCore.Interfaces.DTO;

namespace ISPU_Alarm.PL.Views;

public partial class SchedulePage : ContentView
{
    private static readonly string[] Days = ["Пн", "Вт", "Ср", "Чт", "Пт", "Сб", "Вс"];
    private List<ScheduleDownloadDto> _downloads = [];

    public SchedulePage() => InitializeComponent();

    internal void ShowError(string message) => Empty.Text = message;

    internal void SetDownloads(List<ScheduleDownloadDto> downloads)
    {
        _downloads = downloads;
        Empty.IsVisible = downloads.Count == 0;
        Preview.IsVisible = downloads.Count > 0;
        var duplicates = downloads.GroupBy(d => (d.Target, d.IsTeacher, d.ScheduleType))
            .Where(g => g.Count() > 1).Select(g => g.Key).ToHashSet();
        string Title(ScheduleDownloadDto d)
        {
            if (!duplicates.Contains((d.Target, d.IsTeacher, d.ScheduleType))) return d.Target;
            var owner = d.Pages[0].Owner;
            string division = !d.IsTeacher && owner.Faculty != null ? owner.Faculty + ", " : "";
            var period = d.Pages[0].Period;
            string dates = period?.Start is DateOnly date ? $" · с {date:dd.MM.yyyy}" : "";
            return $"{d.Target} ({division}№ {owner.ExternalId}){dates}";
        }
        Versions.ItemsSource = downloads.Select(d => $"{Title(d)} · {d.ScheduleType}" +
            (d.IsPartial ? " (частично)" : "")).ToList();
        if (downloads.Count > 0)
        {
            Versions.SelectedIndex = 0;
            Render(0);
        }
    }

    private void OnVersion(object? sender, EventArgs e) => Render(Versions.SelectedIndex);

    private void Render(int index)
    {
        if (index < 0 || index >= _downloads.Count) return;
        var download = _downloads[index];
        var pages = download.Pages;
        Period.Text = pages.FirstOrDefault(p => p.Period != null)?.Period?.Header;
        Rows.ItemsSource = pages.Where(p => p.ParseWarning == null && p.Slots != null)
            .SelectMany(p => p.Slots!.Where(s => !s.IsContinuation)
                .Select(s => (Page: p, Slot: s)))
            .OrderBy(x => x.Slot.Date).ThenBy(x => x.Slot.Week)
            .ThenBy(x => x.Slot.Day).ThenBy(x => x.Slot.Number)
            .Select(x =>
            {
                var s = x.Slot;
                string day = Days[s.Day - 1];
                string when = s.Date is DateOnly date ? $"{day}, {date:dd.MM.yyyy}" : $"Неделя {s.Week} · {day}";
                string group = x.Page.Owner.Subgroup is string sub ? $" · подгр. {sub}" : "";
                var end = x.Page.Slots!.FirstOrDefault(t => t.Week == s.Week && t.Day == s.Day &&
                    t.Number == s.Number + s.RowSpan - 1)?.EndTime ?? s.EndTime;
                return $"{when} · {s.StartTime:hh\\:mm}-{end:hh\\:mm}{group}\n{Describe(s, download.IsTeacher)}";
            }).ToList();
    }

    private static string Describe(ScheduleSlotDto slot, bool isTeacher)
    {
        if (slot.Lessons.Count == 0) return slot.Text;
        return string.Join("\n", slot.Lessons.Select(lesson =>
        {
            if (!lesson.IsRecognized) return lesson.SourceText;
            string participants = string.Join(", ", isTeacher ? lesson.Groups : lesson.Teachers);
            string note = lesson.Note.Length == 0 ? "" : $"({lesson.Note}) ";
            return $"{note}{lesson.Subject} {lesson.Kind} {participants} {lesson.Room}".Trim();
        }));
    }
}
