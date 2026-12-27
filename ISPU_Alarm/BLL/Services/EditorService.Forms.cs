using System.Globalization;
using ISPU_Alarm.AppCore.Enums;
using ISPU_Alarm.AppCore.Helpers;
using ISPU_Alarm.AppCore.Interfaces.DTO;
using ISPU_Alarm.AppCore.Interfaces.Errors;
using static ISPU_Alarm.AppCore.Helpers.EditorFormats;
using Key = ISPU_Alarm.AppCore.Interfaces.DTO.EditorFieldKeys;
using Col = ISPU_Alarm.AppCore.Interfaces.DTO.EditorRowKeys;
using Opt = ISPU_Alarm.AppCore.Interfaces.DTO.EditorOptionCodes;

namespace ISPU_Alarm.BLL.Services;

internal sealed partial class EditorService
{
    public IReadOnlyList<TimeslotDto> Slots { get; private set; } = [];
    private Dictionary<int, EditorEventDto> _events = [];
    private List<AcademicUnitDto> _units = [];
    private ILookup<int, EventPauseDto> _pauses = Array.Empty<EventPauseDto>().ToLookup(x => 0);
    private ILookup<int, EventExceptionDto> _exceptions = Array.Empty<EventExceptionDto>().ToLookup(x => 0);
    public string[] Pairs { get; private set; } = [];
    public string[] Days { get; private set; } = [];
    public string[] Types { get; private set; } = [];
    private Dictionary<short, LessonTypeDto> _types = [];
    private Dictionary<int, LessonDto> _lessons = [];
    private Dictionary<int, string> _zones = [];
    private readonly Dictionary<EditorEntity, Dictionary<int, string>> _labels = [];
    private readonly Dictionary<EditorEntity, Dictionary<string, int>> _ids = [];
    private int WakeMinutes => (int)(Profile.WakeUpTime ?? TimeSpan.Zero).TotalMinutes;
    private int HomeworkMinutes => (int)(Profile.StartHomeworkTime ?? TimeSpan.Zero).TotalMinutes;

    private void ReadChoices()
    {
        var slots = db.Timeslots();
        var days = db.WeekDays();
        if (slots.Count != 7 || slots.Where((s, i) => s.Id != i + 1 || s.StartTime >= s.EndTime).Any())
            throw new AppErrorException(AppErrorCode.INVALID_LESSON_TIMES);
        if (days.Count != 7 || days.Where((d, i) => d.Id != i + 1).Any())
            throw new AppErrorException(AppErrorCode.INVALID_WEEKDAY_ORDER);
        Slots = slots;
        Days = days.Select(d => d.ShortName).ToArray();
        Pairs = slots.Select(s => $"{s.Id} ({TimeText((int)s.StartTime.TotalMinutes)}-{TimeText((int)s.EndTime.TotalMinutes)})").ToArray();
        var types = db.LessonTypes();
        _types = types.ToDictionary(t => t.Id);
        Types = types.Select(t => t.Name).ToArray();
        if (Types.Length == 0) throw new InvalidDataException();
    }

    // В черновике сохраняется подпись. При совпадении имён она включает идентификатор.
    private void DirectoryRows(EditorEntity entity, List<EditorRow> items)
    {
        _rows[entity] = items;
        foreach (var group in items.GroupBy(r => r[Key.Title], StringComparer.OrdinalIgnoreCase))
        {
            bool suffix = group.Count() > 1 || group.Key == StandardTune;
            foreach (var row in group)
                row[Col.Label] = row[Key.Title] + (suffix ? $" / #{row.Id}" : "");
        }
        var used = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        foreach (var row in items)
            while (!used.Add(row[Col.Label])) row[Col.Label] += $" / #{row.Id}";
        _labels[entity] = items.ToDictionary(r => r.Id, r => r[Col.Label]);
        _ids[entity] = items.ToDictionary(r => r[Col.Label], r => r.Id);
    }

    private void ReadDirectories()
    {
        _units = db.Units();
        DirectoryRows(EditorEntity.GROUP, _units.Select(x => Form(x.Id,
            (Key.Title, x.FullName), (Col.FullName, x.FullName), (Col.Name, x.Name), (Key.Group, x.Name),
            (Col.StudyYear, x.StudyYear), (Key.Course, x.StudyYear), (Key.Subgroup, x.SubNumber),
            (Key.UnitKind, x.SubNumber == null ? Opt.Group : Opt.Subgroup))).ToList());
        DirectoryRows(EditorEntity.TEACHER, db.Teachers().Select(x => Form(x.Id,
            (Key.Title, x.Name), (Col.Name, x.Name), (Key.FullName, x.Name))).ToList());
        DirectoryRows(EditorEntity.ROOM, db.Rooms().Select(x => Form(x.Id,
            (Key.Title, x.Name), (Col.Name, x.Name))).ToList());
        DirectoryRows(EditorEntity.SUBJECT, db.Subjects().Select(x => Form(x.Id,
            (Key.Title, x.Name), (Col.Name, x.Name))).ToList());
    }

    // Только здесь результаты чтения получают строковые ключи динамической формы.
    private static EditorRow Form(int id, params (string Key, object? Value)[] fields)
    {
        var row = new EditorRow { [Col.Id] = id.ToString(CultureInfo.InvariantCulture) };
        PutFields(row, fields);
        return row;
    }

    private static void PutFields(EditorRow row, params (string Key, object? Value)[] fields)
    {
        foreach (var (key, value) in fields)
        {
            if (value == null) continue;
            row[key] = value switch
            {
                bool flag => flag ? "1" : "0",
                DateOnly day => day.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture),
                DateTime time => Stamp(time),
                _ => Convert.ToString(value, CultureInfo.InvariantCulture) ?? ""
            };
        }
    }

    private EditorRow EventForm(EditorEventDto item)
    {
        var e = item.Event;
        var row = Form(e.Id, (Col.Title, e.Title), (Col.Description, e.Description),
            (Col.Enabled, e.Enabled), (Col.Kind, e.Kind.ToString().ToLowerInvariant()));
        if (item.Timing is { } t)
            PutFields(row, (Col.IsRecurring, t.Frequency != null), (Col.OneTimeStart, t.OneTimeStart),
                (Col.OneTimeEnd, t.OneTimeEnd), (Col.RecFrequency, t.Frequency), (Col.RecInterval, t.Interval),
                (Col.RecStartDate, t.StartDate), (Col.RecUntilDate, t.UntilDate), (Col.DaysOfWeek, t.DaysOfWeek),
                (Col.RecStartTime, t.StartMinutes), (Col.RecEndTime, t.EndMinutes));
        if (item.Alarm is { } a)
            PutFields(row, (Col.Mode, a.Mode.Code()), (Col.SemesterId, a.SemesterId),
                (Col.DaysOfWeek, a.DaysOfWeek), (Col.FromDate, a.FromDate), (Col.ThroughDate, a.ThroughDate),
                (Col.AnchorEventId, a.AnchorEventId), (Col.OffsetMinutes, a.OffsetMinutes), (Col.MelodyId, a.MelodyId),
                (Col.LostAnchor, a.LostAnchor), (Key.Calculation, a.UseQuestionnaire ? Opt.ProfileOffset : Opt.Manual),
                (Key.Sound, Switch(a.SoundEnabled)), (Key.Vibration, Switch(a.VibrationEnabled)),
                (Key.Flash, Switch(a.FlashlightBlink)), (Key.MiniGame, Switch(a.GameEnabled)),
                (Key.Repeat, Switch(a.RepeatEnabled)), (Key.RepeatSignal, Switch(a.RepeatEnabled)),
                (Key.RepeatAfter, TimeText(a.RepeatIntervalSeconds ?? 300)), (Key.Count, a.RepeatMaxCount ?? 3),
                (Key.Snooze, TimeText(a.SnoozeSeconds ?? 300)));
        if (item.Lesson is { } l)
        {
            string Names(EditorEntity entity, IReadOnlyList<int> ids) => string.Join("|", ids.Select(id => _labels[entity][id]));
            PutFields(row, (Col.WeekDayId, l.WeekDayId), (Col.Term, l.SemesterId), (Col.Source, l.Source),
                (Key.ScheduleType, _categories.FirstOrDefault(x => x.Id == l.ScheduleTypeId)?.SourceLabel ?? Categories[0]),
                (Key.Type, l.LessonTypeId is short type ? _types[type].Name : ""),
                (Key.Subject, l.SubjectId is int subject ? _labels[EditorEntity.SUBJECT][subject] : e.Title),
                (Key.Note, l.Note ?? ""), (Key.Groups, Names(EditorEntity.GROUP, l.AcademicUnitIds)),
                (Key.Teachers, Names(EditorEntity.TEACHER, l.TeacherIds)), (Key.Rooms, Names(EditorEntity.ROOM, l.ClassroomIds)),
                (Key.Pair, Pairs[l.TimeslotId - 1]), (Key.Day, Days[l.WeekDayId - 1]),
                (Key.Week, l.WeekNumber == 1 ? Opt.FirstWeek : Opt.SecondWeek),
                (Key.Recognition, l.IsPartial ? Opt.Partial : Opt.Full));
        }
        return row;
    }

    private static EditorRow GameForm(EditorGameDto g) => Form(g.Id, (Key.Title, g.Name), (Key.Game, g.Name),
        (Key.Purpose, g.Alarm ? Opt.DismissAlarm : Opt.RegularGame), (Col.StartedAt, g.StartedAt),
        (Col.FinishedAt, g.FinishedAt), (Col.Score, g.Score), (Col.Seconds, (g.FinishedAt - g.StartedAt)?.TotalSeconds),
        (Key.Outcome, g.Outcome switch { "won" => Opt.Won, "lost" => Opt.Lost, "aborted" => Opt.Aborted, _ => Opt.Incomplete }));

    private static EditorRow HistoryForm(EditorHistoryDto entry)
    {
        var h = entry.History;
        return Form(h.Id, (Key.Title, h.Target ?? entry.SourceUrl), (Key.ScheduleType, h.ScheduleType),
            (Key.Course, h.StudyYear), (Col.Target, h.Target), (Col.SemesterId, h.SemesterId), (Col.FetchedAt, h.FetchedAt),
            (Col.PageCount, h.PageCount), (Col.LessonCount, h.LessonCount), (Col.FullCount, h.FullCount),
            (Col.PartialCount, h.PartialCount), (Key.Role, h.Role == "teacher" ? Opt.Teacher : Opt.Group),
            (Key.Activity, h.IsActive ? Opt.Active : Opt.Inactive), (Key.Status, h.Status switch
            {
                "ok" => Opt.Success, "partial" => Opt.Partial, "failed" => Opt.Failed,
                "empty" => Opt.Empty, "cancelled" => Opt.Cancelled, _ => Opt.Processing
            }));
    }
}
