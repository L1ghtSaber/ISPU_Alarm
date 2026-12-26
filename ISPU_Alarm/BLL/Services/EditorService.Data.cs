using ISPU_Alarm.AppCore.Interfaces.Repository;
using ISPU_Alarm.AppCore.Interfaces.Services;

using ISPU_Alarm.AppCore.Interfaces.DTO;
using System.Text.Json;
using System.Text.Json.Serialization;
using System.Globalization;

namespace ISPU_Alarm.BLL.Services;

[JsonSerializable(typeof(Dictionary<string, string>), TypeInfoPropertyName = "Draft")]
internal partial class EditorJson : JsonSerializerContext { }

internal sealed partial class EditorService : EditorState, IEditorService
{
    private readonly IEditorRepository db;
    public EditorService(IEditorRepository repository) => db = repository;
    public EditorState State => this;
    private static readonly string[] Codes = ["daily", "weekly", "monthly", "yearly"];
    private static readonly string[] ModesDb = ["standalone", "event", "first_lesson", "wake_up", "homework"];
    private readonly Dictionary<string, List<EditorRow>> _rows = [];
    public List<EditorRow> Rows(string entity) => _rows[entity];
    public string[] NamesOf(string entity) => Rows(entity).Select(r => r["label"]).ToArray();
    public EditorRow Profile { get; private set; } = new();
    private List<SemesterDto> _terms = [];
    private List<EditorRow> _categories = [];
    public string[] Categories => _categories.Select(r => r["source_label"]).ToArray();
    public string[] Terms => _terms.Select(Term).ToArray();
    public string[] GamesList { get; private set; } = [];
    public EditorRow Values => new(Current.Values);
    public string[] Tunes => ["Станд.", .. NamesOf(Tune)];
    public string TuneLabel => Rows(Tune).FirstOrDefault(r => r["id"] == Get("melody_id"))?.Get("label")
        ?? (Get("melody_id") == "" ? "Станд." : "Мелодия удалена");
    public int Advance => Profile.Number("travel_minutes") + Profile.Number("get_ready_minutes") + Profile.Number("extra_before_lesson_minutes");
    private static string Term(SemesterDto t) => $"{(t.Term == 1 ? "I" : "II")} сем. {t.StartYear % 100:00}-{(t.StartYear + 1) % 100:00} гг.";
    private SemesterDto? Semester(string name) => _terms.FirstOrDefault(t => name is "" or "Текущий" ? t.CanDownload : Term(t) == name);
    private static string Switch(bool on) => on ? "Вкл." : "Выкл.";
    private static string DateText(string value) => DateTime.TryParse(value, CultureInfo.InvariantCulture, DateTimeStyles.None, out var d)
        ? d.ToString("dd.MM.yyyy") : "";
    private static string DayText(int mask) => string.Join("|", Days.Where((_, i) => (mask & 1 << i) != 0));
    private static int Mask(EditorRow row) => Days.Select((d, i) => row.List("Дни").Contains(d) ? 1 << i : 0).Sum();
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
            Profile = db.Profile().FirstOrDefault() ?? new();
            _terms = db.Semesters().Select(r =>
                SemesterCalendar.Describe(new() { Id = r.Id, StartYear = r.Number("start_year"), Term = r.Number("term") },
                    DateOnly.FromDateTime(today))).ToList();
            _categories = db.Categories();
            GamesList = db.Games().Select(r => r["name"]).ToArray();
            _rows[Tune] = db.Melodies();
            _rows[Group] = db.Units();
            _rows[Teacher] = db.Teachers();
            _rows[Room] = db.Rooms();
            _rows[Subject] = db.Subjects();
            _rows[Sleep] = db.SleepRecords();
            _rows[Homework] = db.HomeworkRecords();
            _rows[Game] = db.GameRecords();
            _rows[Download] = db.Downloads();
            var events = db.Events();
            _rows[Lesson] = events.Where(r => r["kind"] == "lesson").ToList();
            _rows[Personal] = events.Where(r => r["kind"] == "personal").ToList();
            _rows[Alarm] = events.Where(r => r["kind"] == "alarm").ToList();
            foreach (string entity in new[] { Tune, Group, Teacher, Room, Subject, Sleep, Homework, Game, Download, Lesson, Personal, Alarm })
            {
                foreach (var row in Rows(entity)) Prepare(entity, row);
                foreach (var group in Rows(entity).GroupBy(r => r["label"], StringComparer.OrdinalIgnoreCase))
                    if (group.Count() > 1 || group.Key == "Станд." || entity is Lesson or Personal or Alarm or Download or Sleep or Homework)
                        foreach (var row in group) row["label"] += $" / #{row.Id}";
            }
            var byId = events.ToDictionary(r => r.Id);
            foreach (var r in Rows(Alarm).Where(r => r.ContainsKey("anchor_event_id")))
            {
                if (!byId.TryGetValue(r.Number("anchor_event_id"), out var anchor)) continue;
                r["К чему"] = anchor["kind"] == "lesson" ? Lesson : Personal;
                r["Событие для сигнала"] = anchor["label"];
            }
            foreach (var p in db.Pauses())
                if (byId.TryGetValue(p.Number("event_id"), out var r))
                {
                    var key = AddPeriod(r, "Паузы");
                    r[key + "С"] = DateText(p["from_date"]);
                    r[key + "По"] = DateText(p["through_date"]);
                }
            foreach (var p in db.Exceptions())
                if (byId.TryGetValue(p.Number("event_id"), out var r))
                {
                    var key = AddPeriod(r, "Исключения");
                    r[key + "Повторение"] = DateText(p["original_start"]);
                    r[key + "original"] = p["original_start"];
                    if (!byId.TryGetValue(p.Number("replacement_event_id"), out var child)) continue;
                    r[key + "Действие"] = "Заменить";
                    r[key + "replacement"] = child["id"];
                    foreach (string field in new[] { "Название", "Время", "Начало", "Конец", "Пара", "Предмет", "Тип", "Аудитории", "Описание", "Примечание" })
                        r[key + field] = child.Get(field);
                }
            _mine = Mine().ToArray();
            _first.Clear();
            RefreshAlarms();
            if (!_restored) Restore();
            foreach (var (key, draft) in _drafts)
                if (key.Item2 == Alarm && draft.Values.TryGetValue("melody_id", out string? selected) &&
                    !Rows(Tune).Any(t => t["id"] == selected)) draft.Values.Remove("melody_id");
        }, snapshot: true);
        _loadedDate = today;
    }

    private void RefreshAlarms()
    {
        _alarmsUntil = DateTime.MinValue;
        var until = DateTime.MaxValue;
        foreach (var alarm in Rows(Alarm).Where(r => r.Get("mode") is "first_lesson" or "event"))
        {
            var next = Next(new EditorRow(alarm));
            if (next is DateTime signal && signal < until) until = signal;
            alarm["Время"] = next?.ToString("HH:mm") ?? "";
            alarm["Дата"] = next?.ToString("dd.MM.yyyy") ?? RecordDate(alarm, RecordStart(alarm));
        }
        _alarmsFrom = DateTimeOffset.Now;
        _alarmsUntil = until;
        DataRevision++;
    }

    private static string RecordStart(EditorRow r) =>
        r.Get("started_at", r.Get("fetched_at", r.Get("one_time_start")));

    private static string RecordDate(EditorRow r, string start) =>
        DateText(r.Get("day", r.Get("rec_start_date", r.Get("from_date", start))));

    private static string AddPeriod(EditorRow r, string name)
    {
        var id = Guid.NewGuid().ToString("N");
        r[name] = string.Join("|", r.List(name).Append(id));
        return name + "/" + id + "/";
    }

    private void Prepare(string entity, EditorRow r)
    {
        string start = RecordStart(r);
        string end = r.Get("finished_at", r.Get("one_time_end"));
        r["Дата"] = RecordDate(r, start);
        if (start.Length >= 16) r["Начало"] = start.Substring(11, 5);
        if (end.Length >= 16) r["Конец"] = end.Substring(11, 5);
        if (entity is Alarm or Personal or Lesson)
        {
            r["Название"] = r["title"];
            r["Описание"] = r.Get("description");
            r["Включён"] = r["Активность"] = Switch(r["enabled"] == "1");
            r["Состояние"] = r["enabled"] == "1" ? "Активные" : "Отключённые";
            r["Событие"] = r["Повторение"] = r.Get("is_recurring") == "1" || entity == Alarm && r["mode"] != "standalone" ? "Период." : "Однокр.";
            if (r.ContainsKey("rec_frequency"))
            {
                r["Частота"] = Frequency[Array.IndexOf(Codes, r["rec_frequency"])];
                r["Интервал"] = r["rec_interval"];
                r["Начало"] = TimeText(r.Number("rec_start_time"));
                if (r.ContainsKey("rec_end_time")) r["Конец"] = TimeText(r.Number("rec_end_time"));
                if (r.ContainsKey("rec_until_date"))
                {
                    r["Завершение"] = "До даты";
                    r["Последняя дата"] = DateText(r["rec_until_date"]);
                }
            }
            r["Дни"] = DayText(r.Number("days_of_week"));
            if (entity == Personal && r.ContainsKey("Конец"))
                r["Длительность"] = TimeText(Duration(r["Начало"], r["Конец"]));
        }
        if (entity == Alarm)
        {
            r[Tune] = Rows(Tune).FirstOrDefault(m => m.Id == r.Number("melody_id"))?.Get("label") ?? "Станд.";
            r["Тип"] = Kinds[Array.IndexOf(ModesDb, r["mode"])];
            r["Время"] = r.Get("Начало", TimeText(Profile.Number(r["mode"] == "homework" ? "start_homework_time" : "wake_up_time")));
            int offset = r.Number("offset_minutes");
            if (r["mode"] is "wake_up" or "homework") r["Время"] = TimeText((Minutes(r["Время"]) + offset + 1440) % 1440);
            r["Момент"] = offset < 0 ? "До" : offset > 0 ? "После" : "В";
            r["Смещение"] = TimeText(Math.Abs(offset));
            r["Расчёт"] = r["use_questionnaire"] == "1" ? "По анкете" : "Вручную";
            r["Звук"] = Switch(r["sound_enabled"] == "1");
            r["Вибрация"] = Switch(r["vibration_enabled"] == "1");
            r["Фонарик"] = Switch(r["flashlight_blink"] == "1");
            r["Мини-игра"] = Switch(r["game_enabled"] == "1");
            r["Повтор"] = r["Повтор сигнала"] = Switch(r["repeat_enabled"] == "1");
            r["Повтор через"] = TimeText(r.ContainsKey("repeat_interval_seconds") ? r.Number("repeat_interval_seconds") : 300);
            r["Количество"] = r.Get("repeat_max_count", "3");
            r["Отложить на"] = TimeText(r.ContainsKey("snooze_seconds") ? r.Number("snooze_seconds") : 300);
        }
        if (entity is Download or Lesson)
        {
            var term = _terms.FirstOrDefault(t => t.Id == r.Number(entity == Lesson ? "term" : "semester_id"));
            if (term != null) r["Семестр"] = Term(term);
        }
        if (entity == Lesson)
        {
            r["Вид расписания"] = _categories.FirstOrDefault(t => t.Id == r.Number("category"))?.Get("source_label") ?? Categories[0];
            r["Название"] = r["Предмет"] = r.Get("subject", r["title"]);
            r["Тип"] = r.Get("type");
            r["Пара"] = Pairs[r.Number("timeslot_id") - 1];
            r["День"] = Days[r.Number("week_day_id") - 1];
            r["Неделя"] = r["week_number"] == "1" ? "I" : "II";
            r["Группы"] = r.Get("groups_list");
            r["Преподаватели"] = r.Get("teachers");
            r["Аудитории"] = r.Get("rooms");
            r["Примечание"] = r.Get("note");
            r["Распознавание"] = r["is_partial"] == "1" ? "Частичные" : "Полные";
            r["Кто"] = r["Группы"] == "" ? Teacher : "Группа";
            r["Владелец/" + r["Кто"]] = r.List(r["Кто"] == Teacher ? "Преподаватели" : "Группы").FirstOrDefault() ?? "";
        }
        if (entity is Sleep or Homework)
        {
            bool sleep = entity == Sleep;
            r[sleep ? "Дата пробуждения" : "Дата начала"] = r["Дата"];
            r["Способ"] = start == "" ? "Длит." : "Интервал";
            r["Будильник"] = r.ContainsKey("session_id") ? "Со связью" : "Без связи";
            r["Длительность"] = TimeText(r.Number("duration_minutes"));
            if (start != "")
            {
                r[sleep ? "Заснул(а)" : "Начал(а)"] = r["Начало"];
                r[sleep ? "Проснулся(-ась)" : "Закончил(а)"] = r["Конец"];
            }
            r["Название"] = r["Дата"] + " / " + r["Длительность"];
        }
        if (entity == Game) r["Длительность"] = TimeText(r.Number("seconds"));
        if (entity == Download) r["Владелец/" + r["Кто"]] = r.Get("target");
        r["label"] = entity == Download ? start + " / " + r["Название"] : r["Название"];
    }

    public void SelectRow(EditorRow row)
    {
        Reset();
        foreach (var pair in row) Set(pair.Key, pair.Value);
        Set(Entity == Download ? "Загрузка" : "Запись", row["label"]);
        Set("Повторение", row.Get("Дата") is { Length: > 0 } d ? d : DateTime.Today.ToString("dd.MM.yyyy"));
    }

    public string[] ReferencedMelodyPaths()
    {
        var paths = db.Melodies().Select(r => r["path"]).ToList();
        void Include(Dictionary<string, string> draft)
        {
            paths.AddRange(draft.GetValueOrDefault("files", "").Split('|', StringSplitOptions.RemoveEmptyEntries));
            if (draft.TryGetValue("path", out var path)) paths.Add(path);
        }
        foreach (var pair in _drafts.Where(x => x.Key.Item2 == Tune)) Include(pair.Value.Values);
        foreach (var r in db.Drafts().Where(d => d["entity"] == Tune))
            Include(JsonSerializer.Deserialize(r["state_json"], EditorJson.Default.Draft) ?? throw new InvalidDataException());
        return paths.ToArray();
    }

    public void Persist()
    {
        if (!_restored) return;
        db.Transaction(() =>
        {
            db.SaveState(Tab, Entity, Mode);
            foreach (var (key, draft) in _drafts)
                db.SaveDraft(key.Item1, key.Item2, draft.Mode, JsonSerializer.Serialize(draft.Values, EditorJson.Default.Draft));
        });
    }

    private void Restore()
    {
        foreach (var r in db.Drafts())
        {
            if (r.Number("action") is < 0 or > 3 || !Names.Contains(r["entity"])) continue;
            Select(r.Number("action"), r["entity"]);
            if (Entity != r["entity"] || !Modes.Contains(r["mode"])) continue;
            Mode = r["mode"];
            try
            {
                foreach (var pair in JsonSerializer.Deserialize(r["state_json"], EditorJson.Default.Draft) ?? [])
                    Set(pair.Key, pair.Value);
            }
            catch (JsonException) { Reset(); }
        }
        var state = db.State().FirstOrDefault();
        if (state != null && state.Number("action") is >= 0 and < 4) Select(state.Number("action"), state["entity"]);
        _restored = true;
    }
}
