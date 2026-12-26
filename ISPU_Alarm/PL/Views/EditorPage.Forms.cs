using static ISPU_Alarm.AppCore.Interfaces.DTO.EditorState;
using ISPU_Alarm.PL.Helpers;
using static ISPU_Alarm.PL.ViewModels.EditorViewModel;
using static ISPU_Alarm.PL.Controls.EditorFields;
using static ISPU_Alarm.PL.Helpers.DrawableElement;

namespace ISPU_Alarm.PL.Views;

public partial class EditorPage
{
    private string[] Groups => _vm.Data.NamesOf(Group);
    private string[] Teachers => _vm.Data.NamesOf(Teacher);
    private string[] Rooms => _vm.Data.NamesOf(Room);
    private string[] Subjects => _vm.Data.NamesOf(Subject);
    private static readonly string[] Frequencies = Frequency;
    private static readonly string[] Sources = ["Анкета и расписание", "Анкета", "Вручную"];
    private string[] AlarmTypes => _vm.State.Get("mode") is "wake_up" or "homework" ? Kinds : Kinds[..3];
    private string[] Games => _vm.Data.GamesList;
    private static string Today => DateTime.Today.ToString("dd.MM.yyyy");
    private static string LastDay => DateTime.Today.AddDays(6).ToString("dd.MM.yyyy");

    private void BuildForm()
    {
        if (_vm.State.Mode == Filter)
        {
            _prefix = "filter/";
            Fold("Какие записи", _vm.State.Entity, Filters, true);
            _prefix = "";
            if (_vm.State.Changing) Fold("Что изменить", "", Changes, true);
        }
        else if (_vm.State.Mode != All)
        {
            if (!_vm.State.Adding && _vm.State.Single)
            {
                if (_vm.State.Entity == Download) DownloadFields(false);
                else
                {
                    if (_vm.State.Entity == Lesson) Placement();
                    Search("Запись", Records(), "Выберите запись");
                }
                if (_vm.State.Entity is Lesson or Personal or Alarm)
                {
                    if (_vm.State.Deleting)
                    {
                        string scope = Pick("Действие", ["Отменить один раз", "Пауза на период", "Удалить все"]);
                        if (scope == "Пауза на период") FramedPeriod(() => Period());
                        else if (scope == "Отменить один раз") DateField("Повторение", Today);
                    }
                    else if (Switches("Изменить", ["Все", "Один раз"]) == "Один раз")
                        DateField("Повторение", Today);
                }
            }
            if (!_vm.State.Deleting)
            {
                switch (_vm.State.Entity)
                {
                    case Tune: MelodyForm(); break;
                    case Lesson: LessonForm(); break;
                    case Personal: PersonalForm(); break;
                    case Alarm: AlarmForm(); break;
                    case Sleep or Homework: Diary(); break;
                    default: DirectoryFields(false); break;
                }
            }
        }
        if (_vm.State.Reading && _vm.State.Entity == Game) Pick("Сортировка", ["По дате", "По результату", "По длительности"]);
        if (WillDelete) Put(Text(Warning(), 15, true));
    }

    private string[] Records()
    {
        if (_vm.State.Entity is not (Download or Lesson)) return _vm.Data.NamesOf(_vm.State.Entity);
        var rows = _vm.Data.Rows(_vm.State.Entity).AsEnumerable();
        string owner = _vm.State.Get(_vm.State.OwnerKey);
        string role = _vm.State.Get("Кто", "Группа");
        string type = _vm.State.Get("Вид расписания");
        string term = _vm.State.Get("Семестр");
        if (term is not ("" or "Текущий")) rows = rows.Where(r => r.Get("Семестр") == term);
        if (type != "") rows = rows.Where(r => r.Get("Вид расписания") == type);
        if (owner != "") rows = rows.Where(r => _vm.State.Entity == Download ? r.Get("target") == owner :
            r.List(role == Teacher ? "Преподаватели" : "Группы").Contains(owner));
        if (_vm.State.Entity == Lesson && _vm.State.Deleting)
            foreach (string key in new[] { "День", "Пара", "Неделя" })
                if (_vm.State.Get(key) != "") rows = rows.Where(r => r.Get(key) == _vm.State.Get(key));
        return rows.Select(r => r["label"]).ToArray();
    }

    private bool SeriesAction => _vm.State.Single && _vm.State.Entity is (Lesson or Personal or Alarm);

    private bool WillDelete => _vm.State.Deleting && (!SeriesAction ||
        _vm.State.Get("Действие", "Отменить повторение") == "Удалить все");

    private string DeleteQuestion() => _vm.State.Mode switch
    {
        All => "Удалить все записи?",
        Filter => "Удалить найденные записи?",
        _ when SeriesAction => "Удалить все?",
        _ => "Удалить запись?"
    };

    private string Warning() => _vm.State.Entity switch
    {
        Teacher or Group => "Занятия без других владельцев будут удалены. Владельца анкеты удалить нельзя.",
        Download => "Восстановить расписание из удалённых загрузок будет нельзя. Занятия и правки сохранятся.",
        Tune => "У связанных будильников будет стандартный сигнал. Исходные файлы сохранятся.",
        Game => $"С будильниками связано {_vm.Data.Rows(Game).Count(r => r["Назначение"] != "Обычная игра")} из {_vm.Data.Rows(Game).Count} результатов. История срабатываний сохранится.",
        _ when SeriesAction => "Будет удалена вся серия, включая повторения. Отменить удаление будет нельзя.",
        _ when _vm.State.Single => "Выбранная запись будет удалена. Отменить удаление будет нельзя.",
        _ when _vm.State.Mode == Filter => "Будут удалены записи, подходящие под фильтр. Отменить удаление будет нельзя.",
        _ => "Все записи этого вида будут удалены. Отменить удаление будет нельзя."
    };

    private void Period(bool defaults = true)
        => Put(BoundsRow("С", Temporal("С", true, defaults ? Today : ""),
            "По", Temporal("По", true, defaults ? LastDay : "")));

    private void Weekdays()
    {
        string key = _prefix + "Дни";
        string[] days = _vm.State.Items(key);
        bool full = Days.All(days.Contains);
        Put(Text("Дни недели:", 17));
        Put(Segments(Days, day => days.Contains(day), day =>
            Change(key, string.Join("|", Days.Where(d => days.Contains(d) != (d == day)))), 14));
        Put(ActionButton("Все дни", "action_select.png",
            full ? "Снять выбор всех дней" : "Выбрать все дни",
            () => Change(key, full ? "" : string.Join("|", Days))));
    }

    private void NumberField(string title, int initial, int max)
    {
        string key = _prefix + title;
        var source = _active;
        bool ready = false;
        var counter = Counter(_vm.State.Get(key, initial.ToString()), 1, max, $"1-{max}", v =>
        {
            if (source != _active || _vm.State.Get(key) == v || ready && !Edited(source)) return;
            _vm.State.Set(key, v);
            if (ready && key == "Интервал" && _vm.State.Entity == Personal && _vm.State.Single)
                RefreshPreview();
        });
        ready = true;
        Put(Row(title, counter));
    }

    private void Timing(bool manual = false)
    {
        if (!manual)
        {
            DateField("Дата", Today);
            if (Switches("Событие", ["Однокр.", "Период."]) == "Однокр.") return;
        }
        Fold("Периодичность", Read("Частота", Frequencies[1]), () =>
        {
            string value = Pick("Частота", Frequencies, Frequencies[1]);
            NumberField("Интервал", 1, 365);
            if (!manual && value == Frequencies[1]) Weekdays();
            if (!manual && Switches("Завершение", ["Без окончания", "До даты"]) == "До даты")
                DateField("Последняя дата", LastDay);
        });
    }

    private void FramedPeriod(Action body)
    {
        var parent = _target;
        var content = new VerticalStackLayout { Spacing = 6 };
        _target = content;
        try { body(); }
        finally { _target = parent; }
        Put(PeriodFrame(content));
    }

    private void Periods(bool exception)
    {
        string name = exception ? "Исключения" : "Паузы";
        string key = _prefix + name;
        string[] ids = _vm.State.Items(key);
        Fold(name, ids.Length == 0 ? "Нет" : ids.Length.ToString(), () =>
        {
            foreach (string id in ids)
            {
                string previous = _prefix;
                _prefix = key + "/" + id + "/";
                FramedPeriod(() =>
                {
                    if (exception)
                    {
                        DateField("Повторение", Today);
                        if (Switches("Действие", ["Отменить", "Заменить"]) == "Заменить")
                        {
                            if (_vm.State.Entity == Lesson) { PairFields(); LessonDetails(); }
                            else
                            {
                                Write("Название", _vm.State.Entity == Alarm ? "напр., подъём" : "напр., тренировка");
                                if (_vm.State.Entity == Alarm) TimeField("Время");
                                else Interval("Начало", "Конец");
                            }
                        }
                    }
                    else
                    {
                        if (_vm.State.Entity == Alarm) Switches("Область", ["Этот буд.", "Все"]);
                        Period();
                    }
                });
                _prefix = previous;
                var remove = Icon("action_delete.png", exception ? "Удалить исключение" : "Удалить паузу", 44, 9);
                remove.HorizontalOptions = LayoutOptions.Start;
                remove.Clicked += (_, _) => Change(key, string.Join("|", ids.Where(v => v != id)));
                Put(remove);
            }
            Put(AddButton(exception ? "Добавить исключение" : "Добавить паузу",
                () => Change(key, string.Join("|", ids.Append(Guid.NewGuid().ToString("N"))))));
        });
    }

    private void ScheduleFields(bool filter)
    {
        string[] terms = ["Текущий", .. _vm.Data.Terms];
        string[] kinds = _vm.Data.Categories;
        Pick("Семестр", filter ? ["Все", .. terms] : terms);
        Pick("Вид расписания", filter ? ["Все", .. kinds] : kinds);
    }

    private void OwnerFields(bool filter = false)
    {
        string role = Pick("Кто", filter ? ["Все", "Группа", Teacher] : ["Группа", Teacher]);
        if (filter) Course(true);
        string[] choices = role switch { Teacher => Teachers, "Группа" => Groups, _ => [.. Groups, .. Teachers] };
        Search("Владелец", choices, role == Teacher ? "напр., Иванов И.И." : "напр., 2-45х",
            storage: "Владелец/" + role);
    }

    private void Placement()
    {
        ScheduleFields(false);
        OwnerFields();
        Switches("Неделя", ["I", "II"]);
        Pick("День", Days, "");
        if (_vm.State.Deleting) Pick("Пара", Pairs);
        else PairFields();
    }

    private void PairFields()
    {
        if (Switches("Пары", ["Одна", "Несколько"]) == "Одна") Pick("Пара", Pairs);
        else PairRange(false);
    }

    private void PairRange(bool filter)
    {
        string[] starts = filter ? ["Любая", .. Pairs] : Pairs[..^1];
        string start = Read("С пары", starts[0]);
        string[] ends = filter ? ["Любая", .. Pairs] : Pairs[(Array.IndexOf(Pairs, start) + 1)..];
        string end = Read("По пару", ends[0]);
        if (!ends.Contains(end)) end = ends[0];
        _vm.State.Set(_prefix + "По пару", end);
        Put(BoundsRow("С пары", ChoiceField("С пары", starts, start, "Первая пара"),
            "По пару", ChoiceField("По пару", ends, end, "Последняя пара")));
    }

    private void LessonDetails()
    {
        Search("Предмет", Subjects, "напр., Математика");
        Pick("Тип", Types, "", "напр., лек.");
        Search("Аудитории", Rooms, "напр., Б301", true);
        Write("Примечание", "напр., с 21.10", multiline: true);
        Write("Описание", "напр., защита лабораторной работы", multiline: true);
    }

    private void LessonForm()
    {
        if (_vm.State.Adding)
        {
            ScheduleFields(false);
            OwnerFields();
        }
        if (_vm.State.TeacherOwner) Search("Группы", Groups, "напр., 2-45х", true);
        else Search("Преподаватели", Teachers, "напр., Иванов И.И.", true);
        if (_vm.State.Adding)
        {
            Switches("Неделя", ["I", "II"]);
            Pick("День", Days, "");
            PairFields();
        }
        if (_vm.Request?.Lesson is { IsRecognized: false } lesson)
        {
            var source = Text(lesson.SourceText, 16);
            Put(Row("Исходный текст", source));
            _updates?.Add(() => source.Text = _vm.Request?.Lesson?.SourceText ?? "");
        }
        LessonDetails();
        Periods(false);
        Periods(true);
    }

    private void PersonalForm()
    {
        Write("Название", "напр., тренировка");
        Timing();
        Interval("Начало", "Конец", "18:00", "19:00");
        DurationField("Длительность", "ЧЧ:ММ", "01:00");
        Toggle("Активность", true);
        Write("Описание", "напр., взять форму и кроссовки", multiline: true);
        if (Read("Событие") == "Период.") { Periods(false); Periods(true); }
    }

    private void AlarmForm()
    {
        if (_vm.State.Single)
        {
            Write("Название", "напр., подъём", "будильник");
            string kind = Pick("Тип", AlarmTypes);
            Toggle("Включён", true);
            if (kind == AlarmTypes[0])
            {
                TimeField("Время", "07:00");
                Timing();
            }
            else if (kind == AlarmTypes[1])
            {
                bool lesson = Switches("К чему", [Lesson, Personal]) == Lesson;
                Search("Событие для сигнала", _vm.Data.NamesOf(lesson ? Lesson : Personal), lesson ? "напр., Математика" : "напр., тренировка");
                if (Switches("Момент", ["До", "В", "После"]) != "В") DurationField("Смещение", "ЧЧ:ММ", "00:15");
            }
            else if (kind == AlarmTypes[2])
            {
                if (Switches("Расчёт", ["По анкете", "Вручную"]) == "Вручную") DurationField("Смещение", "ЧЧ:ММ", "01:40");
                else Calculation();
            }
            _nextSignal = Text("", 16);
            Put(Row("Ближайший сигнал", _nextSignal));
        }
        else
        {
            string source = Pick("Источник", Sources, _vm.Data.Own ? Sources[0] : Sources[1]);
            if (source == Sources[2]) Write("Название", "напр., подъём", "будильник");
            Period();
            Weekdays();
            if (source == Sources[1])
            {
                Toggle("Подъём", true);
                Toggle("Начало д/з");
            }
            else if (source == Sources[0]) Calculation();
            else
            {
                TimeField("Время", "07:00");
                Timing(true);
            }
            if (source != Sources[2]) Switches("Будильники", ["Связ.", "Независ."]);
        }
        Signal();
        Periods(false);
        if (!_vm.State.Single || Read("Событие") == "Период." || Read("Тип", AlarmTypes[0]) != AlarmTypes[0])
            Periods(true);
    }

    private void Calculation()
    {
        var q = _vm.Data.Profile;
        var first = _vm.Data.First(DateTime.Today);
        Fold("Расчёт по анкете", first == null ? "Сегодня нет занятий" : $"{first:HH:mm} / сигнал в {first.Value.AddMinutes(-_vm.Data.Advance):HH:mm}", () =>
        {
            Put(Row("Сборы", Text(TimeText(q.Number("get_ready_minutes")), 16)));
            Put(Row("Дорога", Text(TimeText(q.Number("travel_minutes")), 16)));
            Put(Row("Запас", Text(TimeText(q.Number("extra_before_lesson_minutes")), 16)));
            Put(Row("Итого до пары", Text(TimeText(_vm.Data.Advance), 16)));
        });
    }

    private void Signal()
    {
        Fold("Сигнал", Read("Звук", "Вкл.") == "Вкл." ? _vm.Data.TuneLabel : "Без звука", () =>
        {
            if (Toggle("Звук", true)) MelodyPicker();
            Toggle("Вибрация", true);
            Toggle("Фонарик");
        });
        Fold("Повтор сигнала", Read("Повтор", "Выкл."), () =>
        {
            if (!Toggle("Повтор")) return;
            var source = _active;
            string key = _prefix + "Повтор через";
            Put(Row("Интервал", Counter(_vm.State.Get(key, "05:00"), 1, 5999, "ММ:СС",
                v => { if (source == _active) _vm.State.Set(key, v); }, (entry, icon) => ChooseTimeAsync(entry, icon, "ММ:СС", positive: true))));
            NumberField("Количество", 3, 30);
            DurationField("Отложить на", "ММ:СС", "05:00");
        });
        Fold("Отключение", Read("Мини-игра", "Выкл.") == "Вкл." ? "Мини-игра" : "Обычное", () =>
        {
            if (Toggle("Мини-игра")) Put(Row("Доступные игры", Text(string.Join("\n", Games), 16)));
        });
    }

    private void Diary()
    {
        bool sleep = _vm.State.Entity == Sleep;
        if (_vm.State.Single) DateField(sleep ? "Дата пробуждения" : "Дата начала", Today);
        else
        {
            Period();
            Weekdays();
            Toggle("Из анкеты");
            Switches("Совпадения", ["Пропустить", "Добавить", "Заменить"]);
        }
        if (Switches("Способ", ["Длит.", "Интервал"]) == "Длит.")
            DurationField("Длительность", "ЧЧ:ММ", sleep ? "06:30" : "01:00");
        else if (sleep) Interval("Заснул(а)", "Проснулся(-ась)", "23:30", "06:00");
        else Interval("Начал(а)", "Закончил(а)", "17:00", "18:00");
    }

    private void Course(bool filter) => Pick("Курс", filter ? ["Все", "1", "2", "3", "4", "5"] : ["1", "2", "3", "4", "5"]);

    private string GroupName() => _vm.State.Get("Курс", "1") + "-" + _vm.State.Get("Группа") +
        (_vm.State.Get("Вид") == "Подгруппа" ? _vm.State.Get("Подгруппа") : "");

    private void DirectoryFields(bool filter)
    {
        if (filter) Pick("Использование", ["Все", "Используемые", "Неиспользуемые"]);
        if (_vm.State.Entity == Group)
        {
            string kind = Pick("Вид", filter ? ["Все", "Группа", "Подгруппа"] : ["Группа", "Подгруппа"]);
            Course(filter);
            Write("Группа", "напр., 45");
            if (kind != "Группа") Write("Подгруппа", "напр., х");
            if (!filter)
            {
                _groupName = Text(GroupName(), 16);
                Put(Row("Итоговое имя", _groupName));
            }
        }
        else if (_vm.State.Entity == Teacher) Write("ФИО", "напр., Иванов И.И.");
        else Write("Название", _vm.State.Entity == Room ? "напр., Б301" : "напр., Математика");
        if (!filter) return;
        if (_vm.State.Entity == Room) Write("Корпус", "напр., Б");
        if (_vm.State.Entity is Room or Teacher) Search("Предмет", Subjects, "напр., Математика");
        if (_vm.State.Entity is Teacher or Subject) Search("Группа", Groups, "напр., 2-45х");
        if (_vm.State.Entity == Subject)
        {
            Course(true);
            Search("Преподаватель", Teachers, "напр., Иванов И.И.");
            Pick("Тип", ["Все", .. Types]);
        }
    }

    private void DownloadFields(bool filter)
    {
        ScheduleFields(filter);
        OwnerFields(filter);
        if (!filter) { Pick("Загрузка", Records(), ""); return; }
        Period(false);
        Pick("Состояние", ["Все", "Успешные", "Частичные", "Ошибочные", "Пустые", "Отменённые", "В обработке"]);
        Pick("Активность", ["Все", "Активные", "Неактивные"]);
    }

    private void Filters()
    {
        switch (_vm.State.Entity)
        {
            case Download: DownloadFields(true); return;
            case Tune:
                Write("Название", "Часть названия");
                Write("Файл", "Имя файла");
                Write("Путь", "Часть пути");
                Pick("Использование", ["Все", "Используемые", "Неиспользуемые"]);
                return;
            case Teacher or Subject or Room or Group: DirectoryFields(true); return;
            case Lesson:
                ScheduleFields(true);
                Course(true);
                Search("Группы", Groups, "напр., 2-45х", true);
                Search("Предмет", Subjects, "напр., Математика");
                Fold("Дополнительно", "", () =>
                {
                    Search("Типы", Types, "напр., лек.", true);
                    Search("Преподаватели", Teachers, "напр., Иванов И.И.", true);
                    Search("Аудитории", Rooms, "напр., Б301", true);
                    Switches("Неделя", ["Обе", "I", "II"]);
                    Weekdays();
                    PairRange(true);
                    Period(false);
                    Pick("Состояние", ["Все", "Активные", "Отменённые"]);
                    Pick("Распознавание", ["Все", "Полные", "Частичные"]);
                });
                return;
        }
        Period(false);
        if (_vm.State.Entity == Game)
        {
            Pick("Игра", ["Все", .. Games]);
            Pick("Назначение", ["Все", "Обычная игра", "Отключение будильника"]);
            Pick("Исход", ["Все", "Победа", "Поражение", "Прервана", "Не завершена"]);
            Put(BoundsRow("Результат от", ScoreField("Результат от", "напр., 10"),
                "До", ScoreField("Результат до", "напр., 100")));
            Interval("Запуск от", "Запуск до");
            Interval("Длительность от", "Длительность до", duration: "ММ:СС");
            return;
        }
        Weekdays();
        Interval("Начало от", "Начало до");
        if (_vm.State.Entity != Alarm)
            Interval("Длительность от", "Длительность до", duration: "ЧЧ:ММ");
        if (_vm.State.Entity is Sleep or Homework)
        {
            Interval("Окончание от", "Окончание до");
            Pick("Способ", ["Все", "Длит.", "Интервал"]);
            Pick("Будильник", ["Все", "Со связью", "Без связи"]);
            return;
        }
        Write("Название", _vm.State.Entity == Alarm ? "напр., подъём" : "напр., тренировка");
        Pick("Повторение", ["Все", "Однокр.", "Период."]);
        Pick("Частота", ["Все", .. Frequencies]);
        Pick("Состояние", ["Все", "Активные", "Отключённые", "Отменённые"]);
        if (_vm.State.Entity != Alarm) return;
        Pick("Тип", ["Все", .. Kinds]);
        foreach (string field in new[] { "Звук", "Вибрация", "Мини-игра", "Повтор сигнала" })
            Switches(field, ["Все", "Вкл.", "Выкл."]);
    }

    private string[] ChangeFields() => _vm.State.Entity switch
    {
        Lesson => ["Группы", "Предмет", "Тип", "Преподаватели", "Аудитории", "Неделя", "День", "Пара", "Примечание"],
        Personal => ["Название", "Начало", "Длительность", "Описание", "Активность"],
        Tune => ["Название"],
        Alarm => ["Название", "Время", "Активность", "Звук", Tune, "Вибрация", "Мини-игра", "Повтор сигнала"],
        _ => ["Дата", "Начало", "Длительность"]
    };

    private void Changes()
    {
        if (_vm.State.Entity == Tune)
        {
            var action = Pick("Название / действие", ["Не менять", "Задать", "Префикс", "Суффикс", "Заменить"], label: "Название");
            if (action == "Заменить") Write("Было", "Найти текст");
            if (action != "Не менять") Write("Название", "Новое значение");
            return;
        }
        foreach (string field in ChangeFields())
        {
            bool set = field is "Группы" or "Преподаватели" or "Аудитории";
            string[] options = set ? ["Не менять", "Добавить", "Убрать", "Заменить", "Задать состав", "Очистить"] :
                field is "Предмет" or "Тип" or "Примечание" or "Описание" ? ["Не менять", "Задать", "Очистить"] :
                field is "Начало" or "Время" ? ["Не менять", "Задать", "Раньше", "Позже"] : ["Не менять", "Задать"];
            string action = Pick(field + " / действие", options, label: field);
            if (action is "Не менять" or "Очистить") continue;
            if (set)
            {
                string[] items = field == "Группы" ? Groups : field == "Преподаватели" ? Teachers : Rooms;
                if (action == "Заменить") Search(field + " / было", items, "Выберите значение");
                Search(field, items, "Выберите значение", action != "Заменить");
                continue;
            }
            switch (field)
            {
                case Tune: MelodyPicker(); break;
                case "Предмет": Search(field, Subjects, "напр., Математика"); break;
                case "Неделя": Switches(field, ["I", "II"]); break;
                case "Тип": Pick(field, Types); break;
                case "День": Pick(field, Days, ""); break;
                case "Пара": Pick(field, Pairs); break;
                case "Начало" or "Время":
                    if (action == "Задать") TimeField(field);
                    else DurationField("Сдвиг", "ЧЧ:ММ");
                    break;
                case "Дата": DateField(); break;
                case "Длительность": DurationField(field, "ЧЧ:ММ"); break;
                case "Название": Write(field, _vm.State.Entity == Alarm ? "напр., подъём" : "напр., тренировка"); break;
                case "Описание": Write(field, "напр., взять форму и кроссовки", multiline: true); break;
                case "Примечание": Write(field, "напр., с 21.10", multiline: true); break;
                default: Toggle(field); break;
            }
        }
    }
}
