using ISPU_Alarm.AppCore.Interfaces.DTO;
using ISPU_Alarm.AppCore.Helpers;
using ISPU_Alarm.AppCore.Interfaces.Repository;
using ISPU_Alarm.AppCore.Interfaces.Services;
using System.Globalization;

namespace ISPU_Alarm.BLL.Services;

internal sealed partial class EditorService
{
    public List<EditorRow> Plan { get; private set; } = [];
    public int Found { get; private set; }
    public int Skipped { get; private set; }
    private static string Today => DateTime.Today.ToString("dd.MM.yyyy");
    private static DateTime Date(string value) => DateTime.TryParseExact(value, "dd.MM.yyyy",
        CultureInfo.InvariantCulture, DateTimeStyles.None, out var date) ? date : throw new InvalidOperationException("Проверьте дату.");
    private static string Iso(DateTime date) => date.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture);
    private static string Stamp(DateTime date) => date.ToString("yyyy-MM-dd HH:mm:ss", CultureInfo.InvariantCulture);
    private static int Minutes(string text, int max = 1439)
    {
        var parts = text.Split(':');
        if (parts.Length != 2 || !int.TryParse(parts[0], out int h) || !int.TryParse(parts[1], out int m)
            || h < 0 || h > max / 60 || m is < 0 or > 59 || h * 60 + m > max)
            throw new InvalidOperationException("Проверьте время или длительность.");
        return h * 60 + m;
    }

    private static int Duration(string start, string end) => (Minutes(end) - Minutes(start) + 1439) % 1440 + 1;
    private static string Required(string value, string field) => string.IsNullOrWhiteSpace(value)
        ? throw new InvalidOperationException("Заполните поле «" + field + "».") : value.Trim();

    public IEnumerable<EditorRow> Related(string entity, EditorRow r)
    {
        string field = entity switch { Teacher => "Преподаватели", Room => "Аудитории", Group => "Группы", _ => "Предмет" };
        return Rows(Lesson).Where(l => l.List(field).Contains(r["Название"]));
    }

    private bool Matches(EditorRow r)
    {
        string F(string key) => Get("filter/" + key) is "Все" or "Любая" or "Обе" ? "" : Get("filter/" + key);
        bool Has(string value, string key) => value.Contains(F(key), StringComparison.OrdinalIgnoreCase);
        bool Exact(string key) => F(key) == "" || r.Get(key) == F(key);
        bool cancelled = Entity is Alarm or Personal or Lesson && F("Состояние") == "Отменённые";
        bool Range(string key, string field, int max = 1439)
        {
            string low = F(key + " от"), high = F(key + " до");
            if (low == "" && high == "") return true;
            if (r.Get(field) == "") return false;
            int n = Minutes(r[field], max);
            return (low == "" || n >= Minutes(low, max)) && (high == "" || n <= Minutes(high, max));
        }
        if (!Has(r.Get("Название"), "Название")) return false;
        if (Entity is Tune or Teacher or Room or Subject or Group)
        {
            if (!Has(r.Get("ФИО"), "ФИО") || !Has(r.Get("Файл"), "Файл") || !Has(r.Get("Путь"), "Путь")
                || !r["Название"].StartsWith(F("Корпус"), StringComparison.OrdinalIgnoreCase)) return false;
            if (Entity == Group && (!Exact("Вид") || !Exact("Курс") || !Has(r["Группа"], "Группа") || !Has(r.Get("Подгруппа"), "Подгруппа"))) return false;
            var related = Related(Entity, r);
            bool used = Entity == Tune ? r.Number("uses") > 0 : related.Any();
            if (F("Использование") != "" && used != (F("Использование") == "Используемые")) return false;
            if (Entity is Teacher or Subject or Room && (F("Предмет") + F("Группа") + F("Преподаватель") + F("Курс") + F("Тип")).Length > 0)
                return related.Any(l => Has(l["Предмет"], "Предмет") && Has(l["Группы"], "Группа") &&
                    Has(l["Преподаватели"], "Преподаватель") && (F("Тип") == "" || F("Тип") == l["Тип"]) &&
                    (F("Курс") == "" || l.List("Группы").Any(g => g.StartsWith(F("Курс") + "-"))));
            return true;
        }
        foreach (var k in new[] { "Кто", "Вид расписания", "Неделя", "Распознавание", "Состояние", "Активность",
            "Способ", "Будильник", "Игра", "Назначение", "Исход", "Повторение", "Частота", "Тип", "Звук", "Вибрация", "Мини-игра", "Повтор сигнала" })
            if (!(cancelled && k == "Состояние") && !Exact(k)) return false;
        if (F("Семестр") != "" && Semester(F("Семестр"))?.Id != r.Number(Entity == Lesson ? "term" : "semester_id")) return false;
        if (Entity == Download && (!Exact("Курс") || !Has(r["Название"], "Владелец/" + Get("filter/Кто", "Все")))) return false;
        var lower = F("С") == "" ? DateTime.MinValue : Date(F("С"));
        var upper = F("По") == "" ? DateTime.MaxValue.Date : Date(F("По"));
        if (lower > upper) throw new InvalidOperationException("Проверьте границы периода.");
        var days = Items("filter/Дни");
        if (cancelled)
        {
            bool paused = r.List("Паузы").Any(id => Date(r[$"Паузы/{id}/С"]) <= upper && Date(r[$"Паузы/{id}/По"]) >= lower);
            bool skipped = r.List("Исключения").Any(id => r.Get($"Исключения/{id}/Действие") != "Заменить" &&
                Date(r[$"Исключения/{id}/Повторение"]) >= lower && Date(r[$"Исключения/{id}/Повторение"]) <= upper);
            if (!paused && !skipped) return false;
        }
        if (Entity == Lesson)
        {
            if (!Has(r["Предмет"], "Предмет") || F("Курс") != "" && !r.List("Группы").Any(g => g.StartsWith(F("Курс") + "-"))) return false;
            foreach (var key in new[] { "Группы", "Преподаватели", "Аудитории", "Типы" })
                if (F(key) != "" && !Items("filter/" + key).Intersect(r.List(key == "Типы" ? "Тип" : key)).Any()) return false;
            if (days.Length > 0 && !days.Contains(r["День"])) return false;
            int pair = r.Number("timeslot_id") - 1;
            if (pair < Array.IndexOf(Pairs, F("С пары")) || F("По пару") != "" && pair > Array.IndexOf(Pairs, F("По пару"))) return false;
            if (F("С") + F("По") == "") return true;
            var term = Semester(r.Get("Семестр"));
            if (term == null) return false;
            for (var d = term.StartsOn; d < term.EndsBefore; d = d.AddDays(1))
                if (d.ToDateTime(default) >= lower && d.ToDateTime(default) <= upper && Occurs(r, d.ToDateTime(default), cancelled)) return true;
            return false;
        }
        if (Entity == Alarm && r.Get("mode") is "event" or "first_lesson")
        {
            if (days.Length > 0 && r.Get("Дни") != "" && !days.Intersect(r.List("Дни")).Any()) return false;
            if (r.ContainsKey("from_date") && Date(DateText(r["from_date"])) > upper ||
                r.ContainsKey("through_date") && Date(DateText(r["through_date"])) < lower) return false;
        }
        else if (r.Get("Дата") != "")
        {
            var date = Date(r["Дата"]);
            if (date > upper || (r.ContainsKey("rec_until_date") ? Date(DateText(r["rec_until_date"])) :
                r.ContainsKey("through_date") ? Date(DateText(r["through_date"])) : r["Дата"] != "" && r.Get("Событие") == "Период." ? DateTime.MaxValue : date) < lower) return false;
            if (days.Length > 0 && !(r.Get("Дни") != "" ? days.Intersect(r.List("Дни")).Any() : days.Contains(Days[((int)date.DayOfWeek + 6) % 7]))) return false;
        }
        else if (lower != DateTime.MinValue || upper != DateTime.MaxValue.Date || days.Length > 0) return false;
        if (Entity == Game)
        {
            if (F("Результат от") != "" && (!r.ContainsKey("score") || r.Number("score") < int.Parse(F("Результат от")))) return false;
            if (F("Результат до") != "" && (!r.ContainsKey("score") || r.Number("score") > int.Parse(F("Результат до")))) return false;
        }
        return Range("Начало", Entity == Alarm ? "Время" : "Начало") && Range("Запуск", "Начало") &&
            Range("Окончание", "Конец") && Range("Длительность", "Длительность", Entity == Game ? 9999999 : 1440);
    }

    private bool Occurs(EditorRow r, DateTime day, bool includeCancelled = false)
    {
        if (r.Get("enabled") == "0" || r.Get("continuation") == "1") return false;
        if (!includeCancelled)
        {
            foreach (var id in r.List("Паузы"))
                if (Date(r.Get($"Паузы/{id}/С", Today)) <= day &&
                    Date(r.Get($"Паузы/{id}/По", DateTime.Today.AddDays(6).ToString("dd.MM.yyyy"))) >= day) return false;
            if (r.List("Исключения").Any(id => Date(r.Get($"Исключения/{id}/Повторение", Today)) == day)) return false;
        }
        if (r.Get("kind") == "lesson")
        {
            var term = Semester(r.Get("Семестр"));
            if (term == null) return false;
            DateOnly? Read(string k) => r.ContainsKey(k) ? DateOnly.Parse(r[k], CultureInfo.InvariantCulture) : null;
            return AcademicCalendar.Includes(term, new("", Read("start_date"), Read("end_date"),
                r.ContainsKey("first_academic_week") ? r.Number("first_academic_week") : null),
                new(r.Number("week_number"), r.Number("week_day_id"), r.Number("timeslot_id"), "", "") { Date = Read("occurrence_date") },
                DateOnly.FromDateTime(day));
        }
        if (r.Get("Дата") == "") return false;
        var first = Date(r["Дата"]);
        if (day < first || r.ContainsKey("Последняя дата") && day > Date(r["Последняя дата"])) return false;
        int step = Math.Max(1, r.Number("Интервал")), delta = (day - first).Days;
        return r.Get("rec_frequency") switch
        {
            "daily" => delta % step == 0,
            "weekly" => (delta + ((int)first.DayOfWeek + 6) % 7) / 7 % step == 0 && r.List("Дни").Contains(Days[((int)day.DayOfWeek + 6) % 7]),
            "monthly" => day.Day == first.Day && ((day.Year - first.Year) * 12 + day.Month - first.Month) % step == 0,
            "yearly" => day.Day == first.Day && day.Month == first.Month && (day.Year - first.Year) % step == 0,
            _ => first == day
        };
    }

    private IEnumerable<EditorRow> Mine()
    {
        int? term = Semester("")?.Id;
        var lessons = Rows(Lesson).Where(r => r.Number("term") == term);
        if (Profile.ContainsKey("teacher_id"))
        {
            int id = Profile.Number("teacher_id");
            var teacher = Rows(Teacher).FirstOrDefault(t => t.Id == id);
            if (teacher == null) return [];
            return lessons.Where(r => r.List("Преподаватели").Contains(teacher["name"]));
        }
        int unit = Profile.Number("academic_unit_id");
        var group = Rows(Group).FirstOrDefault(g => g.Id == unit);
        if (group == null) return [];
        string name = group["study_year"] + "-" + group["name"];
        return lessons.Where(r => r.List("Группы").Any(n => n == group["full_name"] || n == name));
    }

    private EditorRow[] _mine = [];
    private readonly Dictionary<DateTime, DateTime?> _first = [];
    public bool Own => _mine.Length > 0;
    private static int Start(EditorRow r) => r.ContainsKey("starts_at") ? r.Number("starts_at") :
        Minutes(r.Get("kind") == "lesson" ? r["Пара"].Substring(3, 5) : r["Начало"]);
    public DateTime? First(DateTime day)
    {
        if (_first.TryGetValue(day, out var cached)) return cached;
        int? time = _mine.Where(r => Occurs(r, day)).Select(r => (int?)Start(r)).Min();
        return _first[day] = time.HasValue ? day.AddMinutes(time.Value) : null;
    }

    public DateTime? FirstPersonalDate()
    {
        var first = DateOnly.FromDateTime(Date(Get("Дата", Today)));
        var last = Get("Завершение") == "До даты"
            ? DateOnly.FromDateTime(Date(Get("Последняя дата", DateTime.Today.AddDays(6).ToString("dd.MM.yyyy"))))
            : DateOnly.MaxValue;
        int step = int.Parse(Get("Интервал", "1"));
        if (step < 1) throw new InvalidOperationException("Проверьте интервал.");
        string frequency = Get("Частота", Frequency[1]);
        int mask = frequency == Frequency[1] ? Mask(Values) : 0;
        if (frequency == Frequency[1] && mask == 0) return null;

        int Day(string key, string fallback) => DateOnly.FromDateTime(Date(Get(key, fallback))).DayNumber;
        var pauses = Items("Паузы").Select(id => (
            From: Day($"Паузы/{id}/С", Today),
            To: Day($"Паузы/{id}/По", DateTime.Today.AddDays(6).ToString("dd.MM.yyyy")))).ToArray();
        var exceptions = Items("Исключения").Select(id => Day($"Исключения/{id}/Повторение", Today)).ToHashSet();

        // границы недель и шаг отсчитываются от исходной даты, в том числе после паузы
        long monday = AcademicCalendar.Monday(first).DayNumber;
        for (long n = first.DayNumber; n <= last.DayNumber; n++)
        {
            if (frequency == Frequency[1])
            {
                long week = (n - monday) / 7;
                long skip = week % step;
                if (skip != 0)
                {
                    n = monday + (week + step - skip) * 7 - 1;
                    continue;
                }
                if ((mask & (1 << (int)((n - monday) % 7))) == 0) continue;
            }
            else if (frequency == Frequency[0])
            {
                long delta = n - first.DayNumber;
                n += (step - delta % step) % step;
                if (n > last.DayNumber) break;
            }
            else
            {
                var day = DateOnly.FromDayNumber((int)n);
                int months = (day.Year - first.Year) * 12 + day.Month - first.Month;
                long interval = frequency == Frequency[2] ? step : 12L * step;
                if (months % interval != 0 || day.Day > first.Day ||
                    first.Day > DateTime.DaysInMonth(day.Year, day.Month))
                {
                    long next = months + interval - months % interval;
                    if (next > (9999 - first.Year) * 12 + 12 - first.Month) break;
                    n = first.AddMonths((int)next).DayNumber - 1;
                    continue;
                }
                n += first.Day - day.Day;
                if (n > last.DayNumber) break;
            }
            if (exceptions.Contains((int)n)) continue;
            int through = -1;
            foreach (var pause in pauses)
                if (pause.From <= n && n <= pause.To) through = Math.Max(through, pause.To);
            if (through < 0) return DateOnly.FromDayNumber((int)n).ToDateTime(TimeOnly.MinValue);
            n = through;
        }
        return null;
    }

    public DateTime? Next(EditorRow r)
    {
        string kind = r.Get("Тип", Kinds[0]);
        var anchor = kind == Kinds[1]
            ? Rows(r.Get("К чему", Lesson)).FirstOrDefault(x => x["label"] == r.Get("Событие для сигнала"))
            : null;
        int shift = kind == Kinds[2] ? r.Get("Расчёт") == "Вручную" ? -Minutes(r.Get("Смещение", "01:40")) : -Advance :
            kind == Kinds[1] && r.Get("Момент") != "В" ? Minutes(r.Get("Смещение", "00:15")) * (r.Get("Момент") == "После" ? 1 : -1) : 0;
        if (kind is "Подъём" or "Начало д/з") shift = r.Number("offset_minutes");
        if (kind == Kinds[1] && anchor == null || kind == Kinds[2] && !Own) return null;
        if (kind == Kinds[0])
        {
            var date = Date(r.Get("Дата", Today));
            if (r.Get("Событие") != "Период.") return date.AddMinutes(Minutes(r.Get("Время", "07:00")));
            r["Дата"] = date.ToString("dd.MM.yyyy");
            r["rec_frequency"] = Codes[Array.IndexOf(Frequency, r.Get("Частота", Frequency[1]))];
        }
        for (int i = -1; i < 370; i++)
        {
            var day = DateTime.Today.AddDays(i);
            if (kind != Kinds[0] && (r.ContainsKey("from_date") && day < Date(DateText(r["from_date"])) ||
                r.ContainsKey("through_date") && day > Date(DateText(r["through_date"])) ||
                r.Number("days_of_week") != 0 && (r.Number("days_of_week") & 1 << (((int)day.DayOfWeek + 6) % 7)) == 0)) continue;
            DateTime? basis = kind switch
            {
                "Самост." => Occurs(r, day) ? day.AddMinutes(Minutes(r.Get("Время", "07:00"))) : null,
                "К первой паре" => First(day),
                "К событию" => anchor != null && Occurs(anchor, day) ? day.AddMinutes(Start(anchor)) : null,
                _ => day.AddMinutes(Profile.Number(kind == "Подъём" ? "wake_up_time" : "start_homework_time"))
            };
            if (basis?.AddMinutes(shift) >= DateTime.Now) return basis.Value.AddMinutes(shift);
        }
        return null;
    }

    public void Build(string[] fields)
    {
        Plan = [];
        Found = Skipped = 0;
        if (Adding)
        {
            if (Entity == Tune)
            {
                foreach (var id in Items("files"))
                    Plan.Add(new() { ["Название"] = Required(Single ? Get("Название") : Get("title/" + id), "Название"), ["file_name"] = Get("file/" + id), ["path"] = id });
            }
            else if (Mode == Generate) GenerateRows();
            else if (Entity == Lesson && Get("Пары") == "Несколько")
            {
                for (int i = Math.Max(0, Array.IndexOf(Pairs, Get("С пары"))); i <= Array.IndexOf(Pairs, Get("По пару")); i++)
                    Plan.Add(new(Current.Values) { ["Пара"] = Pairs[i] });
            }
            else Plan.Add(Values);
            Found = Plan.Count;
            return;
        }
        IEnumerable<EditorRow> selected = Rows(Entity);
        if (Single)
        {
            int id = Values.Id;
            selected = selected.Where(r => r.Id == id && r["label"] == Get(Entity == Download ? "Загрузка" : "Запись"));
        }
        if (Mode == Filter) selected = selected.Where(Matches);
        if (Entity == Game) selected = Get("Сортировка") switch
        {
            "По результату" => selected.OrderByDescending(r => r.Number("score")),
            "По длительности" => selected.OrderByDescending(r => r.Number("seconds")),
            _ => selected
        };
        foreach (var old in selected)
        {
            Found++;
            if (!Changing) { Plan.Add(old); continue; }
            var row = new EditorRow(old);
            if (Single)
            {
                foreach (var item in Current.Values) row[item.Key] = item.Value;
                if (Entity == Alarm) row["melody_id"] = Get("melody_id");
                if (Entity == Tune && Items("files").Length == 0)
                {
                    row["path"] = old["path"];
                    row["file_name"] = old["file_name"];
                }
                if (Entity == Tune && Items("files").FirstOrDefault() is string file)
                {
                    row["path"] = file;
                    row["file_name"] = Get("file/" + file);
                }
            }
            else
            {
                foreach (var field in fields) Apply(row, field);
                if (fields.All(k => old.Get(k) == row.Get(k))) continue;
            }
            if (Entity == Tune)
            {
                row["Название"] = Required(row.Get("Название"), "Название");
                if (row["Название"] == old["Название"] && row["path"] == old["path"]) continue;
            }
            Plan.Add(row);
        }
    }

    private void Apply(EditorRow row, string field)
    {
        string action = Get(field + " / действие", "Не менять");
        if (action == "Не менять") return;
        string value = Get(field, field switch { "Пара" => Pairs[0], "Неделя" => "I", "Тип" => Types[0],
            "Активность" or "Звук" or "Вибрация" or "Повтор сигнала" or "Мини-игра" => "Выкл.", _ => "" });
        if (Entity == Alarm && field == "Время" && row.Get("mode") is "event" or "first_lesson")
        {
            if (action == "Задать") throw new InvalidOperationException("Для связанных сигналов выберите сдвиг времени.");
            int offset = row.Get("Расчёт") == "По анкете" ? -Advance : row.Number("offset_minutes");
            offset += (action == "Раньше" ? -1 : 1) * Minutes(Get("Сдвиг"));
            if (Math.Abs(offset) >= 1440 || row.Get("mode") == "first_lesson" && offset > 0)
                throw new InvalidOperationException("Проверьте смещение сигнала.");
            row["Расчёт"] = "Вручную";
            row["Момент"] = offset < 0 ? "До" : offset > 0 ? "После" : "В";
            row["Смещение"] = TimeText(Math.Abs(offset));
            row["Время"] = row["Момент"] + " " + row["Смещение"];
            return;
        }
        if (field == Tune) { row["melody_id"] = Get("melody_id"); row[Tune] = TuneLabel; return; }
        if (Entity == Tune)
        {
            string original = row["Название"];
            row[field] = action switch
            {
                "Префикс" => Required(value, field) + original,
                "Суффикс" => original + Required(value, field),
                "Заменить" => original.Replace(Required(Get("Было"), "Было"), value),
                _ => value
            };
            return;
        }
        if (Entity is Sleep or Homework && field == "Начало" && row.Get("Способ") != "Интервал") return;
        if (field is "Группы" or "Преподаватели" or "Аудитории")
        {
            var items = row.List(field);
            var next = Items(field);
            value = action switch
            {
                "Добавить" => string.Join("|", items.Union(next)),
                "Убрать" => string.Join("|", items.Except(next)),
                "Заменить" => string.Join("|", items.Select(x => x == Get(field + " / было") ? value : x).Distinct()),
                _ => value
            };
        }
        if (action is "Раньше" or "Позже")
            value = TimeText((Minutes(row.Get(field)) + (action == "Раньше" ? -1 : 1) * Minutes(Get("Сдвиг")) + 1440) % 1440);
        row[field] = action == "Очистить" ? "" : value;
        if (field == "Активность") row["Включён"] = value;
        if (field == "Повтор сигнала") row["Повтор"] = value;
        if (field is "Длительность" or "Начало" && row.Get("Начало") != "")
            row["Конец"] = TimeText((Minutes(row["Начало"]) + Minutes(row.Get("Длительность"), 1440)) % 1440);
    }

    private void GenerateRows()
    {
        var from = Date(Get("С", Today));
        var to = Date(Get("По", DateTime.Today.AddDays(6).ToString("dd.MM.yyyy")));
        if (to < from) throw new InvalidOperationException("Проверьте период.");
        if (Items("Дни").Length == 0) throw new InvalidOperationException("Выберите дни недели.");
        string source = Get("Источник", Own ? "Анкета и расписание" : "Анкета");
        var diary = Rows(Entity).ToLookup(r => r.Get("Дата"));
        var rule = Values;
        rule["Дата"] = from.ToString("dd.MM.yyyy");
        rule["rec_frequency"] = Codes[Array.IndexOf(Frequency, Get("Частота", Frequency[1]))];
        for (var date = from; date <= to; date = date.AddDays(1))
        {
            if (!Items("Дни").Contains(Days[((int)date.DayOfWeek + 6) % 7])) continue;
            string day = date.ToString("dd.MM.yyyy");
            if (Entity != Alarm)
            {
                var existing = diary[day].ToArray();
                if (existing.Length > 0 && Get("Совпадения", "Пропустить") == "Пропустить") { Skipped++; continue; }
                var row = Values;
                row["Дата"] = day;
                if (Get("Из анкеты") == "Вкл.")
                {
                    row["Способ"] = "Длит.";
                    row["Длительность"] = TimeText(Profile.Number(Entity == Sleep ? "sleep_minutes" : "homework_interval_minutes"));
                }
                if (Get("Совпадения") == "Заменить") row["replace"] = string.Join("|", existing.Select(x => x["id"]));
                Plan.Add(row);
                continue;
            }
            void AddAlarm(DateTime start, string kind)
            {
                bool linked = source != "Вручную" && Get("Будильники") != "Независ.";
                Plan.Add(new(Current.Values) { ["Дата"] = start.ToString("dd.MM.yyyy"), ["Время"] = start.ToString("HH:mm"),
                    ["Название"] = source == "Вручную" ? Get("Название", "будильник") : kind == Kinds[2] ? "Подъём" : kind,
                    ["Тип"] = linked ? kind : Kinds[0], ["basis"] = Iso(date), ["Событие"] = "Однокр." });
            }
            if (source == "Анкета")
            {
                if (Get("Подъём", "Вкл.") == "Вкл.") AddAlarm(date.AddMinutes(Profile.Number("wake_up_time")), Kinds[3]);
                if (Get("Начало д/з") == "Вкл.") AddAlarm(date.AddMinutes(Profile.Number("start_homework_time")), Kinds[4]);
            }
            else if (source == "Вручную")
            {
                if (Occurs(rule, date)) AddAlarm(date.AddMinutes(Minutes(Get("Время", "07:00"))), Kinds[0]);
            }
            else if (First(date) is DateTime first) AddAlarm(first.AddMinutes(-Advance), Kinds[2]);
            else Skipped++;
        }
    }
}
