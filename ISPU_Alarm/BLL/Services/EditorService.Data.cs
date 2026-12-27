using Key = ISPU_Alarm.AppCore.Interfaces.DTO.EditorFieldKeys;
using Col = ISPU_Alarm.AppCore.Interfaces.DTO.EditorRowKeys;
using Opt = ISPU_Alarm.AppCore.Interfaces.DTO.EditorOptionCodes;
using ISPU_Alarm.AppCore.Enums;
using ISPU_Alarm.AppCore.Interfaces.Repository;
using ISPU_Alarm.AppCore.Interfaces.Services;
using ISPU_Alarm.AppCore.Interfaces.DTO;
using System.Text.Json;
using System.Text.Json.Serialization;
using System.Globalization;
using ISPU_Alarm.AppCore.Helpers;
using static ISPU_Alarm.AppCore.Helpers.EditorFormats;

namespace ISPU_Alarm.BLL.Services;

[JsonSerializable(typeof(Dictionary<string, string>), TypeInfoPropertyName = "Draft")]
internal partial class EditorJson : JsonSerializerContext { }

internal sealed partial class EditorService : IEditorService
{
    private readonly IEditorRepository db;

    public EditorService(IEditorRepository repository) => db = repository;

    private readonly EditorState _state = new();

    public IEditorState State => _state;
    // значения старых черновиков и имена, сохраняемые как данные
    private const string StandardTune = "Станд.", RemovedTune = "Мелодия удалена", DefaultAlarmTitle = "будильник";
    private static readonly string[] Codes = ["daily", "weekly", "monthly", "yearly"];
    private readonly Dictionary<EditorEntity, List<EditorRow>> _rows = [];
    public IReadOnlyList<EditorRow> Rows(EditorEntity entity) => _rows[entity];
    public string[] NamesOf(EditorEntity entity) => Rows(entity).Select(r => r[Col.Label]).ToArray();
    public QuestionnaireDto Profile { get; private set; } = new();
    private List<SemesterDto> _terms = [];
    private List<EditorScheduleTypeDto> _categories = [];
    public string[] Categories => _categories.Select(r => r.SourceLabel).ToArray();
    public IReadOnlyList<SemesterDto> Terms => _terms;
    public string[] GamesList { get; private set; } = [];
    public EditorRow Values => new(_state.Current.Values);
    public string? SelectedTune => Rows(EditorEntity.TUNE).FirstOrDefault(r => r[Col.Id] == _state.Get(Col.MelodyId))?.Get(Col.Label);
    public int Advance => (Profile.TravelMinutes ?? 0) + (Profile.GetReadyMinutes ?? 0) + (Profile.ExtraBeforeLessonMinutes ?? 0);
    private SemesterDto? Semester(string name) => name is "" or Opt.Current
        ? _terms.FirstOrDefault(t => t.CanDownload) : _termsByCode.GetValueOrDefault(name);
    private readonly Dictionary<string, SemesterDto> _termsByCode = [];

    private static string Switch(bool on) => on ? Opt.On : Opt.Off;
    private static string DateText(string value) => DateTime.TryParse(value, CultureInfo.InvariantCulture, DateTimeStyles.None, out var d)
        ? d.ToString("dd.MM.yyyy") : "";
    private string DayText(int mask) => string.Join("|", Days.Where((_, i) => (mask & 1 << i) != 0));

    private Dictionary<int, MelodyDto> _melodies = [];
    private List<SleepRecordDto> _sleep = [];
    private List<HomeworkRecordDto> _homework = [];
    private readonly Dictionary<(EditorEntity, string), int> _anchorIds = [];
    private bool _restored;
    private DateTime _loadedDate;
    private DateTimeOffset _alarmsFrom;
    private DateTime _alarmsUntil;
    public int DataRevision { get; private set; }

    public void Reload()
    {
        var now = DateTimeOffset.Now;
        var today = now.Date;
        if (_loadedDate == today && db.IsSnapshotCurrent())
        {
            if (now.Offset != _alarmsFrom.Offset || now < _alarmsFrom || now.DateTime >= _alarmsUntil)
                RefreshAlarms();
            return;
        }
        db.Transaction(() =>
        {
            Profile = db.Profile() ?? new();
            ReadChoices();
            _terms = db.Semesters().Select(s => SemesterCalendar.Describe(s, DateOnly.FromDateTime(today))).ToList();
            _termsByCode.Clear();
            foreach (var term in _terms) _termsByCode.TryAdd(TermCode(term), term);
            _categories = db.Categories();
            GamesList = db.Games().ToArray();
            ReadDirectories();
            var melodies = db.Melodies();
            _melodies = melodies.ToDictionary(m => m.Id);
            _rows[EditorEntity.TUNE] = melodies.Select(ToRow).ToList();
            _sleep = db.SleepRecords();
            _homework = db.HomeworkRecords();
            _rows[EditorEntity.SLEEP] = _sleep.Select(x => DiaryRow(x.Id, x.Day, x.StartedAt,
                x.FinishedAt, x.DurationMinutes, x.SessionId)).ToList();
            _rows[EditorEntity.HOMEWORK] = _homework.Select(x => DiaryRow(x.Id, x.Day, x.StartedAt,
                x.FinishedAt, x.DurationMinutes, x.SessionId)).ToList();
            _rows[EditorEntity.GAME] = db.GameRecords().Select(GameForm).ToList();
            _rows[EditorEntity.DOWNLOAD] = db.Downloads().Select(HistoryForm).ToList();
            var records = db.Events();
            _events = records.ToDictionary(x => x.Event.Id);
            var pauses = db.Pauses();
            var exceptions = db.Exceptions();
            _pauses = pauses.ToLookup(x => x.EventId ?? 0);
            _exceptions = exceptions.ToLookup(x => x.EventId);
            _lessons = records.Where(x => x.Lesson != null).ToDictionary(x => x.Event.Id, x => x.Lesson!);
            _zones = records.Where(x => x.Timing != null).ToDictionary(x => x.Event.Id, x => x.Timing!.TimeZone);
            _rows[EditorEntity.LESSON] = records.Where(x => x.Event.Kind == EventKind.LESSON).Select(EventForm).ToList();
            _rows[EditorEntity.PERSONAL] = records.Where(x => x.Event.Kind == EventKind.PERSONAL).Select(EventForm).ToList();
            _rows[EditorEntity.ALARM] = records.Where(x => x.Event.Kind == EventKind.ALARM).Select(EventForm).ToList();
            foreach (var entity in new[] { EditorEntity.TUNE, EditorEntity.GROUP, EditorEntity.TEACHER,
                EditorEntity.ROOM, EditorEntity.SUBJECT, EditorEntity.SLEEP, EditorEntity.HOMEWORK,
                EditorEntity.GAME, EditorEntity.DOWNLOAD, EditorEntity.LESSON, EditorEntity.PERSONAL, EditorEntity.ALARM })
            {
                foreach (var row in Rows(entity)) Prepare(entity, row);
                if (_labels.ContainsKey(entity))
                {
                    foreach (var row in Rows(entity)) row[Col.Label] = _labels[entity][row.Id];
                    continue;
                }
                foreach (var group in Rows(entity).GroupBy(r => r[Col.Label], StringComparer.OrdinalIgnoreCase))
                    if (group.Count() > 1 || group.Key == StandardTune || entity is EditorEntity.LESSON or EditorEntity.PERSONAL or EditorEntity.ALARM or EditorEntity.DOWNLOAD or EditorEntity.SLEEP or EditorEntity.HOMEWORK)
                        foreach (var row in group) row[Col.Label] += $" / #{row.Id}";
            }
            _anchorIds.Clear();
            foreach (var entity in new[] { EditorEntity.LESSON, EditorEntity.PERSONAL })
                foreach (var row in Rows(entity)) _anchorIds.Add((entity, row[Col.Label]), row.Id);
            var byId = Rows(EditorEntity.LESSON).Concat(Rows(EditorEntity.PERSONAL))
                .Concat(Rows(EditorEntity.ALARM)).ToDictionary(r => r.Id);
            foreach (var r in Rows(EditorEntity.ALARM).Where(r => r.ContainsKey(Col.AnchorEventId)))
            {
                if (!byId.TryGetValue(r.Number(Col.AnchorEventId), out var anchor)) continue;
                r[Key.AnchorKind] = anchor[Col.Kind] == "lesson" ? Opt.Lesson : Opt.Personal;
                r[Key.Anchor] = anchor[Col.Label];
            }
            foreach (var p in pauses)
                if (byId.TryGetValue(p.EventId ?? 0, out var r))
                {
                    var key = AddPeriod(r, Key.Pauses);
                    r[key + Key.From] = p.FromDate.ToString("dd.MM.yyyy");
                    r[key + Key.Through] = p.ThroughDate.ToString("dd.MM.yyyy");
                }
            foreach (var p in exceptions)
                if (byId.TryGetValue(p.EventId, out var r))
                {
                    var key = AddPeriod(r, Key.Exceptions);
                    r[key + Key.Occurrence] = DateText(Stamp(p.OriginalStart));
                    r[key + Col.Original] = Stamp(p.OriginalStart);
                    if (!byId.TryGetValue(p.ReplacementEventId ?? 0, out var child)) continue;
                    r[key + Key.Action] = Opt.Replace;
                    r[key + Col.Replacement] = child[Col.Id];
                    foreach (string field in new[] { Key.Title, Key.Time, Key.Start, Key.End, Key.Pair, Key.Subject, Key.Type, Key.Rooms, Key.Description, Key.Note })
                        r[key + field] = child.Get(field);
                }
            _mine = Mine().ToArray();
            _first.Clear();
            RefreshAlarms();
            if (!_restored) Restore();
            foreach (var (key, draft) in _state.Drafts)
                if (key.Item2 == EditorEntity.ALARM && draft.Values.TryGetValue(Col.MelodyId, out string? selected) &&
                    !Rows(EditorEntity.TUNE).Any(t => t[Col.Id] == selected)) draft.Values.Remove(Col.MelodyId);
        }, snapshot: true);
        _loadedDate = today;
    }

    private void RefreshAlarms()
    {
        _alarmsUntil = DateTime.MinValue;
        var until = DateTime.MaxValue;
        foreach (var alarm in Rows(EditorEntity.ALARM))
        {
            if (_events[alarm.Id].Alarm is not { Mode: AlarmMode.FIRST_LESSON or AlarmMode.EVENT } settings) continue;
            var next = NextLinked(settings);
            if (next is DateTime signal && signal < until) until = signal;
            alarm[Key.Time] = next?.ToString("HH:mm") ?? "";
            alarm[Key.Date] = next?.ToString("dd.MM.yyyy") ?? RecordDate(alarm, RecordStart(alarm));
        }
        _alarmsFrom = DateTimeOffset.Now;
        _alarmsUntil = until;
        DataRevision++;
    }

    private static string RecordStart(EditorRow r) =>
        r.Get(Col.StartedAt, r.Get(Col.FetchedAt, r.Get(Col.OneTimeStart)));

    private static string RecordDate(EditorRow r, string start) =>
        DateText(r.Get(Col.Day, r.Get(Col.RecStartDate, r.Get(Col.FromDate, start))));

    private static string AddPeriod(EditorRow r, string name)
    {
        var id = Guid.NewGuid().ToString("N");
        r[name] = string.Join("|", r.List(name).Append(id));
        return name + "/" + id + "/";
    }

    private void Prepare(EditorEntity entity, EditorRow r)
    {
        string start = RecordStart(r);
        string end = r.Get(Col.FinishedAt, r.Get(Col.OneTimeEnd));
        r[Key.Date] = RecordDate(r, start);
        if (start.Length >= 16) r[Key.Start] = start.Substring(11, 5);
        if (end.Length >= 16) r[Key.End] = end.Substring(11, 5);
        if (entity is EditorEntity.ALARM or EditorEntity.PERSONAL or EditorEntity.LESSON)
        {
            r[Key.Title] = r[Col.Title];
            r[Key.Description] = r.Get(Col.Description);
            r[Key.Enabled] = r[Key.Activity] = Switch(r[Col.Enabled] == "1");
            r[Key.Status] = r[Col.Enabled] == "1" ? Opt.Active : Opt.Disabled;
            r[Key.Event] = r[Key.Occurrence] = r.Get(Col.IsRecurring) == "1" || entity == EditorEntity.ALARM && AlarmModeCodes.Parse(r[Col.Mode]) != AlarmMode.STANDALONE ? Opt.Recurring : Opt.Once;
            if (r.ContainsKey(Col.RecFrequency))
            {
                r[Key.Frequency] = Frequency[Array.IndexOf(Codes, r[Col.RecFrequency])];
                r[Key.Interval] = r[Col.RecInterval];
                r[Key.Start] = TimeText(r.Number(Col.RecStartTime));
                if (r.ContainsKey(Col.RecEndTime)) r[Key.End] = TimeText(r.Number(Col.RecEndTime));
                if (r.ContainsKey(Col.RecUntilDate))
                {
                    r[Key.EndRule] = Opt.Until;
                    r[Key.LastDate] = DateText(r[Col.RecUntilDate]);
                }
            }
            r[Key.Days] = DayText(r.Number(Col.DaysOfWeek));
            if (entity == EditorEntity.PERSONAL && r.ContainsKey(Key.End))
                r[Key.Duration] = TimeText(Duration(r[Key.Start], r[Key.End]));
        }
        if (entity == EditorEntity.ALARM)
        {
            r[Key.Tune] = Rows(EditorEntity.TUNE).FirstOrDefault(m => m.Id == r.Number(Col.MelodyId))?.Get(Col.Label) ?? StandardTune;
            var mode = AlarmModeCodes.Parse(r[Col.Mode]) ?? throw new IndexOutOfRangeException();
            r[Key.Type] = AlarmModeCodes.Draft(mode);
            r[Key.Time] = r.Get(Key.Start, TimeText(mode == AlarmMode.HOMEWORK ? HomeworkMinutes : WakeMinutes));
            int offset = r.Number(Col.OffsetMinutes);
            if (mode is AlarmMode.WAKE_UP or AlarmMode.HOMEWORK) r[Key.Time] = TimeText((Minutes(r[Key.Time]) + offset + 1440) % 1440);
            r[Key.Moment] = offset < 0 ? Opt.Before : offset > 0 ? Opt.After : Opt.At;
            r[Key.Offset] = TimeText(Math.Abs(offset));
        }
        if (entity is EditorEntity.DOWNLOAD or EditorEntity.LESSON)
        {
            var term = _terms.FirstOrDefault(t => t.Id == r.Number(entity == EditorEntity.LESSON ? Col.Term : Col.SemesterId));
            if (term != null) r[Key.Semester] = TermCode(term);
        }
        if (entity == EditorEntity.LESSON)
        {
            r[Key.Title] = r[Key.Subject];
            r[Key.Role] = r[Key.Groups] == "" ? Opt.Teacher : Opt.Group;
            r[Key.OwnerPrefix + r[Key.Role]] = r.List(r[Key.Role] == Opt.Teacher ? Key.Teachers : Key.Groups).FirstOrDefault() ?? "";
        }
        if (entity is EditorEntity.SLEEP or EditorEntity.HOMEWORK)
        {
            bool sleep = entity == EditorEntity.SLEEP;
            r[sleep ? Key.WakeDate : Key.StartDate] = r[Key.Date];
            r[Key.Method] = start == "" ? Opt.Duration : Opt.Interval;
            r[Key.Alarm] = r.ContainsKey(Col.SessionId) ? Opt.Linked : Opt.Unlinked;
            r[Key.Duration] = TimeText(r.Number(Col.DurationMinutes));
            if (start != "")
            {
                r[sleep ? Key.FellAsleep : Key.Started] = r[Key.Start];
                r[sleep ? Key.Woke : Key.Finished] = r[Key.End];
            }
            r[Key.Title] = r[Key.Date] + " / " + r[Key.Duration];
        }
        if (entity == EditorEntity.GAME) r[Key.Duration] = TimeText(r.Number(Col.Seconds));
        if (entity == EditorEntity.DOWNLOAD) r[Key.OwnerPrefix + r[Key.Role]] = r.Get(Col.Target);
        r[Col.Label] = entity == EditorEntity.DOWNLOAD ? start + " / " + r[Key.Title] : r[Key.Title];
    }

    public void SelectRow(EditorRow row)
    {
        _state.Reset();
        foreach (var pair in row) _state.Set(pair.Key, pair.Value);
        _state.Set(_state.Entity == EditorEntity.DOWNLOAD ? Key.Download : Key.Record, row[Col.Label]);
        _state.Set(Key.Occurrence, row.Get(Key.Date) is { Length: > 0 } d ? d : DateTime.Today.ToString("dd.MM.yyyy"));
    }

    public string[] ReferencedMelodyPaths()
    {
        var paths = db.Melodies().Select(r => r.Path).ToList();
        void Include(Dictionary<string, string> draft)
        {
            paths.AddRange(draft.GetValueOrDefault(Key.Files, "").Split('|', StringSplitOptions.RemoveEmptyEntries));
            if (draft.TryGetValue(Col.Path, out var path)) paths.Add(path);
        }
        foreach (var pair in _state.Drafts.Where(x => x.Key.Item2 == EditorEntity.TUNE)) Include(pair.Value.Values);
        foreach (var r in db.Drafts().Where(d => d.Entity == EditorEntity.TUNE.Code()))
            Include(JsonSerializer.Deserialize(r.Json, EditorJson.Default.Draft) ?? throw new InvalidDataException());
        return paths.ToArray();
    }

    public void Persist()
    {
        if (!_restored) return;
        db.Transaction(() =>
        {
            db.SaveState(_state.Tab, _state.Entity, _state.Mode);
            foreach (var (key, draft) in _state.Drafts)
                db.SaveDraft(key.Item1, key.Item2, draft.Mode, JsonSerializer.Serialize(draft.Values, EditorJson.Default.Draft));
        });
    }

    private void Restore()
    {
        foreach (var r in db.Drafts())
        {
            if (r.Action is < 0 or > 3 || EditorEntityCodes.Parse(r.Entity) is not { } entity) continue;
            _state.Select(r.Action, entity);
            if (_state.Entity != entity || EditorScopeCodes.Parse(r.Mode) is not { } mode || !_state.Modes.Contains(mode)) continue;
            _state.Mode = mode;
            try
            {
                foreach (var pair in JsonSerializer.Deserialize(r.Json, EditorJson.Default.Draft) ?? [])
                    _state.Set(pair.Key, pair.Value);
            }
            catch (JsonException) { _state.Reset(); }
        }
        var state = db.State();
        if (state != null && state.Action is >= 0 and < 4) _state.Select(state.Action, EditorEntityCodes.Parse(state.Entity));
        _restored = true;
    }
}
