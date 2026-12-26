using ISPU_Alarm.AppCore.Interfaces.DTO;
using ISPU_Alarm.AppCore.Interfaces.Repository;
using ISPU_Alarm.AppCore.Interfaces.Services;

using System.Text.RegularExpressions;

namespace ISPU_Alarm.BLL.Services;

internal sealed partial class EditorService
{
    public List<string> Save()
    {
        if (Reading || Plan.Count == 0) throw new InvalidOperationException("Нет записей для сохранения.");
        List<string> remove = [];
        db.Transaction(() =>
        {
            foreach (var row in Plan)
            {
                if (Entity == Tune && !Adding)
                {
                    string path = Rows(Tune).Single(r => r.Id == row.Id)["path"];
                    if (Deleting || path != row["path"]) remove.Add(path);
                }
                if (Changing && Entity == Alarm && !Single && Get(Tune + " / действие") == "Задать" &&
                    new[] { "Название", "Время", "Активность", "Звук", "Вибрация", "Мини-игра", "Повтор сигнала" }
                        .All(key => Get(key + " / действие", "Не менять") == "Не менять"))
                {
                    db.SetMelody(row.Id, row.Number("melody_id") == 0 ? null : row.Number("melody_id"));
                    continue;
                }
                if (Deleting)
                {
                    if (Single && Entity is Lesson or Personal or Alarm && Get("Действие") != "Удалить все")
                    {
                        if (Get("Действие") == "Пауза на период") Pause(row.Id, Values, "");
                        else Exception(row.Id, Original(row, Get("Повторение", Today)), null);
                    }
                    else Delete(row.Id);
                    continue;
                }
                int id = Adding ? 0 : row.Id;
                switch (Entity)
                {
                    case Tune:
                        string title = Required(row.Get("Название"), "Название");
                        if (id == 0) db.AddMelody(title, row["file_name"], row["path"]);
                        else db.ChangeMelody(title, row["file_name"], row["path"], id);
                        break;
                    case Group:
                        string group = Required(row.Get("Группа"), "Группа");
                        string? sub = row.Get("Вид") == "Подгруппа" ? Required(row.Get("Подгруппа"), "Подгруппа") : null;
                        Unit(id, row.Get("Курс", "1"), group, sub);
                        break;
                    case Teacher or Room or Subject:
                        string key = Entity == Teacher ? "ФИО" : "Название";
                        string name = Required(row.Get(key), key);
                        if (id == 0) db.AddName(Entity, name);
                        else db.ChangeName(Entity, name, id);
                        break;
                    case Sleep or Homework: SaveDiary(row, id); break;
                    default:
                        if (Changing && Single && Get("Изменить") == "Один раз")
                        {
                            var date = Get("Повторение", Today);
                            string original = Original(Rows(Entity).Single(r => r.Id == id), date);
                            row["Дата"] = date;
                            row["Событие"] = "Однокр.";
                            if (Entity == Alarm) row["Тип"] = Kinds[0];
                            Exception(id, original, SaveEvent(row, 0, true));
                        }
                        else SaveEvent(row, id, false);
                        break;
                }
            }
            db.ClearDraft(Tab, Entity);
        }, check: true);
        Reset();
        return remove;
    }

    private void Delete(int id)
    {
        if (Entity is Lesson or Personal or Alarm)
        {
            var replacements = db.Replacements(id);
            foreach (var r in replacements) db.DeleteEvent(r.Id);
        }
        db.DeleteRecord(Entity, id);
    }

    private void SaveDiary(EditorRow r, int id)
    {
        bool sleep = Entity == Sleep;
        var date = Date(Single ? r.Get(sleep ? "Дата пробуждения" : "Дата начала", Today) : r["Дата"]);
        string? a = null, b = null;
        int duration;
        if (r.Get("Способ") == "Интервал")
        {
            string first = Single || Adding ? r.Get(sleep ? "Заснул(а)" : "Начал(а)", sleep ? "23:30" : "17:00") : r["Начало"];
            string last = Single || Adding ? r.Get(sleep ? "Проснулся(-ась)" : "Закончил(а)", sleep ? "06:00" : "18:00") : r["Конец"];
            duration = Duration(first, last);
            var start = sleep ? date.AddMinutes(Minutes(last) - duration) : date.AddMinutes(Minutes(first));
            a = Stamp(start);
            b = Stamp(start.AddMinutes(duration));
        }
        else duration = Minutes(r.Get("Длительность", sleep ? "06:30" : "01:00"), 1440);
        foreach (string old in r.List("replace")) db.DeleteRecord(Entity, int.Parse(old));
        if (id == 0) db.AddDiary(Entity, Iso(date), a, b, duration);
        else db.ChangeDiary(Entity, Iso(date), a, b, duration, id);
    }

    private int SaveEvent(EditorRow r, int id, bool replacement)
    {
        string title = Entity == Lesson ? r.Get("Предмет") : Required(r.Get("Название", Entity == Alarm ? "будильник" : ""), "Название");
        bool enabled = r.Get(Entity == Alarm ? "Включён" : "Активность", "Вкл.") == "Вкл.";
        if (id == 0)
        {
            db.AddEvent(Entity == Lesson ? "lesson" : Entity == Personal ? "personal" : "alarm", title, r.Get("Описание"), enabled);
            id = (int)db.LastId();
        }
        else
        {
            if (Entity == Alarm && r.Get("lost_anchor") == "1")
                db.ResetAnchor(id);
            db.ChangeEvent(title, r.Get("Описание"), enabled, id);
        }
        if (Entity == Lesson) SaveLesson(r, id, replacement);
        else
        {
            db.DeleteTiming(id);
            if (Entity == Personal || SaveAlarm(r, id)) SaveTiming(r, id);
        }
        if (!replacement && (Single || Adding)) SavePeriods(id, r);
        return id;
    }

    private bool SaveAlarm(EditorRow r, int id)
    {
        string mode = ModesDb[Array.IndexOf(Kinds, r.Get("Тип", Kinds[0]))];
        bool profile = mode == "first_lesson" && r.Get("Расчёт") != "Вручную";
        int? term = null;
        if (mode == "first_lesson")
        {
            if (!Adding && r.ContainsKey("semester_id")) term = r.Number("semester_id");
            else if (!Own) throw new InvalidOperationException("Нет своего расписания на текущий семестр.");
            else term = Semester("")?.Id;
        }
        int? anchor = null;
        int offset = 0;
        if (mode == "event")
        {
            anchor = Rows(r.Get("К чему", Lesson)).SingleOrDefault(x => x["label"] == r.Get("Событие для сигнала"))?.Id
                ?? throw new InvalidOperationException("Выберите событие для сигнала.");
            if (r.Get("Момент") != "В") offset = (r.Get("Момент") == "После" ? 1 : -1) * Minutes(r.Get("Смещение", "00:15"));
        }
        if (mode == "first_lesson" && !profile) offset = -Minutes(r.Get("Смещение", "01:40"));
        if (mode is "wake_up" or "homework" && !Adding && !Single && Get("Время / действие", "Не менять") != "Не менять")
            offset = Minutes(r["Время"]) - Profile.Number(mode == "wake_up" ? "wake_up_time" : "start_homework_time");
        else if (mode is "wake_up" or "homework") offset = r.Number("offset_minutes");
        bool repeat = r.Get("Повтор") == "Вкл.";
        int? melody = r.Number("melody_id") == 0 ? null : r.Number("melody_id");
        if (melody != null && !Rows(Tune).Any(m => m.Id == melody)) throw new InvalidOperationException("Выберите доступную мелодию.");
        var first = mode == "standalone" ? null : r.Get("basis", r.Get("from_date"));
        var last = mode == "standalone" ? null : r.Get("basis", r.Get("through_date"));
        int? days = mode == "standalone" || Mask(r) == 0 ? null : Mask(r);
        db.SaveAlarm(id, mode, term, profile, days, first, last, anchor, offset, r.Get("Мини-игра") == "Вкл.",
            r.Get("Звук", "Вкл.") == "Вкл.", melody, r.Get("Вибрация", "Вкл.") == "Вкл.", repeat,
            repeat ? Minutes(r.Get("Повтор через", "05:00"), 5999) : null, repeat ? int.Parse(r.Get("Количество", "3")) : null,
            repeat ? Minutes(r.Get("Отложить на", "05:00"), 5999) : null, r.Get("Фонарик") == "Вкл.");
        return mode == "standalone";
    }

    private void SaveTiming(EditorRow r, int id)
    {
        var date = Date(r.Get("Дата", Today));
        bool alarm = Entity == Alarm;
        string time = alarm ? r.Get("Время", "07:00") : r.Get("Начало", "18:00");
        int start = Minutes(time);
        int? end = alarm ? null : Minutes(r.Get("Конец", "19:00"));
        if (!alarm && r.Get("Длительность") != "" && Minutes(r["Длительность"], 1440) != Duration(time, r.Get("Конец", "19:00")))
            throw new InvalidOperationException("Согласуйте время начала, окончания и длительность.");
        if (r.Get("Событие") != "Период.")
        {
            db.AddTiming(id,
                Stamp(date.AddMinutes(start)), alarm ? null : Stamp(date.AddMinutes(start + Duration(time, r.Get("Конец", "19:00")))));
            return;
        }
        string frequency = Codes[Array.IndexOf(Frequency, r.Get("Частота", Frequency[1]))];
        if (frequency == "weekly" && Mask(r) == 0) throw new InvalidOperationException("Выберите дни недели.");
        db.AddRecurring(id, frequency, int.Parse(r.Get("Интервал", "1")), Iso(date), r.Get("Завершение") == "До даты" ?
            Iso(Date(r.Get("Последняя дата", DateTime.Today.AddDays(6).ToString("dd.MM.yyyy")))) : null,
            frequency == "weekly" ? Mask(r) : null, start, end, alarm ? null : end <= start ? 1 : 0);
    }

    private void Pause(int id, EditorRow r, string key)
    {
        bool global = r.Get(key + "Область") == "Все";
        string from = Iso(Date(r.Get(key + "С", Today)));
        string to = Iso(Date(r.Get(key + "По", DateTime.Today.AddDays(6).ToString("dd.MM.yyyy"))));
        db.AddPause(global ? "all_alarms" : "event", global ? null : id, from, to);
    }

    private string Original(EditorRow r, string date)
    {
        var day = Date(date);
        if (Entity != Alarm) return Stamp(day.AddMinutes(Start(r)));
        if (DateTime.TryParse(Get("occurrence"), out var occurrence) && occurrence.Date == day) return Stamp(occurrence);
        if (r.Get("Тип") == Kinds[2] && First(day) is DateTime first)
            return Stamp(first.AddMinutes(r.Get("Расчёт") == "Вручную" ? -Minutes(r["Смещение"]) : -Advance));
        if (r.Get("Тип") == Kinds[1])
        {
            var anchor = Rows(r.Get("К чему", Lesson)).FirstOrDefault(x => x.Id == r.Number("anchor_event_id"));
            if (anchor != null) return Stamp(day.AddMinutes(Start(anchor) + r.Number("offset_minutes")));
        }
        return Stamp(day.AddMinutes(Minutes(r.Get("Время", "07:00"))));
    }

    private void Exception(int id, string original, int? replacement)
    {
        long old = db.Replacement(id, original);
        db.SetException(id, original, replacement == null ? "skip" : "replace", replacement);
        if (old > 0 && old != replacement) db.DeleteEvent(old);
    }

    private void SavePeriods(int id, EditorRow r)
    {
        db.DeletePauses(id);
        foreach (var key in r.List("Паузы")) Pause(id, r, $"Паузы/{key}/");
        var old = db.Replacements(id);
        db.ClearExceptions(id);
        foreach (var x in r.List("Исключения"))
        {
            string prefix = $"Исключения/{x}/";
            string date = r.Get(prefix + "Повторение", Today);
            int? child = null;
            if (r.Get(prefix + "Действие") == "Заменить")
            {
                var copy = new EditorRow(r) { ["Дата"] = date, ["Событие"] = "Однокр." };
                foreach (var pair in r.Where(p => p.Key.StartsWith(prefix))) copy[pair.Key[prefix.Length..]] = pair.Value;
                if (Entity == Alarm) copy["Тип"] = Kinds[0];
                if (Entity == Personal) copy.Remove("Длительность");
                int existing = r.Number(prefix + "replacement");
                child = SaveEvent(copy, old.Any(o => o.Id == existing) ? existing : 0, true);
                old.RemoveAll(o => o.Id == child);
            }
            Exception(id, Original(r, date), child);
        }
        foreach (var orphan in old) db.DeleteEvent(orphan.Id);
    }

    private void Unit(int id, string year, string name, string? sub)
    {
        string full = year + "-" + name + sub;
        if (id == 0) db.AddUnit(year, name, sub, full);
        else db.ChangeUnit(year, name, sub, full, id);
    }

    private int Reference(string entity, string name)
    {
        var existing = Rows(entity).FirstOrDefault(x => x["label"] == name);
        if (existing != null) return existing.Id;
        int id = (int)db.FindReference(entity, name);
        if (id != 0) return id;
        if (entity == Group)
        {
            var match = Regex.Match(name, @"^([1-5])-(\d+)(.*)$");
            if (!match.Success) throw new InvalidOperationException("Проверьте название группы.");
            Unit(0, match.Groups[1].Value, match.Groups[2].Value, match.Groups[3].Length == 0 ? null : match.Groups[3].Value);
        }
        else db.AddName(entity, name);
        return (int)db.LastId();
    }

    public IEnumerable<(string Entity, string Name)> Missing(EditorRow r)
    {
        if (Entity != Lesson) yield break;
        foreach (var (entity, key) in new[] { (Teacher, "Преподаватели"), (Room, "Аудитории"), (Group, "Группы"), (Subject, "Предмет") })
            foreach (var name in Members(r, entity, key))
                if (!Rows(entity).Any(x => x["label"] == name || x["Название"] == name)) yield return (entity, name);
    }

    private string[] Members(EditorRow r, string entity, string key)
    {
        var names = r.List(key);
        if ((Adding || Single) && entity == (r.Get("Кто") == Teacher ? Teacher : Group))
        {
            string owner = Required(r.Get("Владелец/" + r.Get("Кто", "Группа")), "Владелец");
            return names.Append(owner).Distinct().ToArray();
        }
        return names;
    }

    private void SaveLesson(EditorRow r, int id, bool replacement)
    {
        int pair = Array.IndexOf(Pairs, r.Get("Пара", Pairs[0])) + 1;
        int day = Array.IndexOf(Days, Required(r.Get("День"), "День")) + 1;
        int? subject = r.Get("Предмет") == "" ? null : Reference(Subject, r["Предмет"]);
        db.SaveLesson(id, pair, day, r.Get("Неделя") == "II" ? 2 : 1, r.Get("Тип"), subject, r.Get("Примечание"));
        var term = Semester(r.Get("Семестр")) ?? throw new InvalidOperationException("Выберите семестр.");
        var category = _categories.Single(c => c["source_label"].Equals(r.Get("Вид расписания", Categories[0]), StringComparison.OrdinalIgnoreCase));
        var source = r.Get("source", "editor");
        bool rebuild = replacement || r.Number("term") != term.Id || r.Number("category") != category.Id ||
            r.Get("Группы") != r.Get("groups_list") || r.Get("Преподаватели") != r.Get("teachers") ||
            (Single && !r.List("Группы").Concat(r.List("Преподаватели")).Contains(r.Get("Владелец/" + r.Get("Кто", "Группа"))));
        if (rebuild) db.ClearSchedule(id);
        foreach (var (entity, key, column) in new[] { (Teacher, "Преподаватели", "teacher_id"),
            (Group, "Группы", "academic_unit_id"), (Room, "Аудитории", "classroom_id") })
        {
            db.ClearMembers(entity, id);
            foreach (var name in Members(r, entity, key))
                db.AddMember(entity, id, Reference(entity, name));
        }
        var owners = db.Owners(id);
        if (owners.Count == 0) throw new InvalidOperationException("У занятия должен остаться владелец.");
        if (!rebuild) return;
        foreach (var owner in owners)
        {
            string col = owner.ContainsKey("teacher_id") ? "teacher_id" : "academic_unit_id";
            long schedule = db.FindSchedule(col, term.Id, source, category.Id, owner[col]);
            if (schedule == 0)
            {
                db.AddSchedule(col, term.Id, source, category.Id, owner[col]);
                schedule = db.LastId();
            }
            db.AddScheduleLesson(schedule, id,
                replacement ? Iso(Date(r["Дата"])) : r.GetValueOrDefault("occurrence_date"));
        }
    }
}
