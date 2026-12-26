using static ISPU_Alarm.AppCore.Interfaces.DTO.EditorState;
using EventKind = ISPU_Alarm.AppCore.DomainModel.EventKind;
using ISPU_Alarm.AppCore.Helpers;
using ISPU_Alarm.AppCore.Interfaces.DTO;
using ISPU_Alarm.PL.Controls;
using ISPU_Alarm.PL.ViewModels;
using static ISPU_Alarm.PL.ViewModels.EditorViewModel;
using static ISPU_Alarm.PL.Controls.EditorFields;
using static ISPU_Alarm.PL.Helpers.DrawableElement;

namespace ISPU_Alarm.PL.Views;

public partial class EditorPage
{
    private string Value(string key, string fallback = "???") =>
        string.IsNullOrWhiteSpace(_vm.State.Get(key)) ? fallback : _vm.State.Get(key);

    private int FirstPair => Math.Max(0, Array.IndexOf(Pairs,
        _vm.State.Get(_vm.State.Get("Пары") == "Несколько" ? "С пары" : "Пара", Pairs[0])));

    private DateTime? NextSignal()
    {
        try { return _vm.Data.Next(_vm.Data.Values); }
        catch (Exception) { return null; }
    }

    private void SyncInterval(string key)
    {
        if (!_intervalInputs.TryGetValue("Начало", out var first) || !_intervalInputs.TryGetValue("Конец", out var last) ||
            !_intervalInputs.TryGetValue("Длительность", out var length)) return;
        bool Parse(string? text, out TimeSpan value) => TimeSpan.TryParseExact(text, @"hh\:mm", null, out value);
        if (!Parse(first.Text, out var start)) return;
        _updatingInterval = true;
        try
        {
            if (key == "Длительность")
            {
                if (!Parse(length.Text, out var duration) && length.Text != "24:00") return;
                last.Text = TimeText(((int)start.TotalMinutes + (int)duration.TotalMinutes) % 1440);
                _vm.State.Set("Конец", last.Text);
            }
            else if (Parse(last.Text, out var end))
            {
                length.Text = TimeText(((int)(end - start).TotalMinutes + 1439) % 1440 + 1);
                _vm.State.Set("Длительность", length.Text);
            }
        }
        finally { _updatingInterval = false; }
    }

    private void RefreshPreview()
    {
        if (_nextSignal != null) _nextSignal.Text = NextSignal()?.ToString("dd.MM.yyyy / HH:mm") ?? "Нет сигнала";
        PreviewPanel.Children.Clear();
        Accept.IsEnabled = false;
        Operation.Text = "";
        if (PendingAudio)
        {
            CountLabel.Text = "Подтвердите ввод для проверки аудиофайлов";
            Operation.Text = "Проверить файлы";
            Accept.IsEnabled = true;
            return;
        }
        try
        {
            _vm.Data.Build(ChangeFields());
            int count = _vm.Data.Plan.Count;
            string verb = _vm.State.Deleting ? "Удалить" : _vm.State.Changing ? "Изменить" : "Добавить";
            CountLabel.Text = _vm.Data.Found == 0 ? "По заданным параметрам ничего не найдено" :
                _vm.State.Adding ? $"Будет создано: {count}" : _vm.State.Changing ? $"Найдено: {_vm.Data.Found} / Изменится: {count}" : $"Найдено: {count}";
            if (_vm.Data.Skipped > 0) CountLabel.Text += $" / Пропущено: {_vm.Data.Skipped}";
            Operation.Text = $"{verb} / {_vm.State.Entity} / {count}";
            if (_vm.State.Deleting && SeriesAction) Operation.Text = _vm.State.Get("Действие", "Отменить один раз") + " / " + _vm.State.Entity;
            bool open = _vm.State.Get("preview", _vm.State.Reading ? "1" : "0") == "1";
            PreviewPanel.Children.Add(Section("Просмотр", "", open, () => Change("preview", open ? "0" : "1")));
            if (open && count > 0)
            {
                if (_vm.State.Single && _vm.State.Entity is Lesson or Personal or Alarm) PreviewPanel.Children.Add(Board(count));
                else AppendResults(0);
            }
            Accept.IsEnabled = count > 0 && !_vm.State.Reading;
        }
        catch (Exception ex) { CountLabel.Text = ex.Message; }
    }

    private void AppendResults(int start)
    {
        int end = Math.Min(start + 50, _vm.Data.Plan.Count);
        for (int i = start; i < end; i++) PreviewPanel.Children.Add(Result(_vm.Data.Plan[i]));
        if (end < _vm.Data.Plan.Count)
            PreviewPanel.Children.Add(AddButton("Показать ещё", () =>
            {
                PreviewPanel.Children.RemoveAt(PreviewPanel.Children.Count - 1);
                AppendResults(end);
            }));
    }

    private View Result(EditorRow row)
    {
        string title = row.Get("Название", _vm.State.Entity), detail = "", stamp = row.Get("Дата");
        string tint = "#EBEBEB";
        switch (_vm.State.Entity)
        {
            case Tune:
                detail = row.Get("file_name");
                stamp = row.Get("path") + (row.ContainsKey("uses") ? $" / Будильников: {row["uses"]}" : "");
                break;
            case Lesson:
                title = row.Get("Предмет");
                detail = row.Get("Преподаватели").Replace("|", ", ") + " / " + row.Get("Группы").Replace("|", ", ");
                stamp = $"{row.Get("Семестр")} / {row.Get("Неделя")} / {row.Get("День")} / {row.Get("Пара")}";
                tint = "#FFF3B8";
                break;
            case Personal:
                stamp += " / " + row.Get("Начало") + "-" + row.Get("Конец");
                tint = "#D7F5DF";
                break;
            case Alarm:
                stamp += " / " + row.Get("Время");
                detail = row.Get("Тип") + " / " + (_vm.Data.Rows(Tune).FirstOrDefault(m => m.Id == row.Number("melody_id"))?.Get("title") ?? "Станд.");
                tint = "#FFE3C6";
                break;
            case Sleep or Homework:
                bool sleep = _vm.State.Entity == Sleep;
                title = (sleep ? "Сон" : "Д/з") + " / " + row.Get("Длительность", sleep ? "06:30" : "01:00");
                if (_vm.State.Single && !_vm.State.Deleting) stamp = row.Get(sleep ? "Дата пробуждения" : "Дата начала", Today);
                if (row.Get("Способ") == "Интервал")
                    stamp += " / " + (sleep ? row.Get("Заснул(а)", "23:30") + "-" + row.Get("Проснулся(-ась)", "06:00")
                        : row.Get("Начал(а)", "17:00") + "-" + row.Get("Закончил(а)", "18:00"));
                tint = sleep ? "#DEE7FF" : "#D4F2EF";
                break;
            case Game:
                stamp += " / " + row["Начало"] + " / " + row["Назначение"];
                detail = row["Исход"] + " / " + row["Длительность"] + " / " + row.Get("score");
                tint = "#EDE1FF";
                break;
            case Download:
                stamp = row["fetched_at"] + " / " + row["Состояние"] + " / " + row["Активность"];
                detail = $"Страниц: {row["page_count"]} / Занятий: {row["lesson_count"]} / Полностью: {row["full_count"]} / Частично: {row["partial_count"]}";
                break;
            default:
                if (!_vm.State.Deleting && !_vm.State.Reading) title = _vm.State.Entity switch
                {
                    Teacher => Value("ФИО"), Group => GroupName(), _ => Value("Название")
                };
                if (!_vm.State.Adding) detail = $"Занятий: {_vm.Data.Related(_vm.State.Entity, row).Count()}";
                break;
        }
        var lines = new VerticalStackLayout { Spacing = 2, Padding = new Thickness(8, 6) };
        if (detail.Length > 0) lines.Children.Add(Text(detail, 12));
        if (stamp.Length > 0) lines.Children.Add(Text(stamp, 13));
        var main = Text(title, 16);
        main.FontAttributes = FontAttributes.Bold;
        lines.Children.Add(main);
        if (_vm.State.Entity == Tune) lines.Children.Add(PlayButton(row["path"]));
        if (_vm.State.Changing && !_vm.State.Single)
            foreach (var field in ChangeFields().Where(f => _vm.State.Get(f + " / действие", "Не менять") != "Не менять"))
                lines.Children.Add(Text(field + ": " + row.Get(field).Replace("|", ", "), 13));
        var content = Columns(1, 0, 0);
        Add(content, lines, 0, 0);
        if (!_vm.State.Reading)
        {
            Add(content, Line(2, true), 0, 1);
            var mark = new Image { Source = Icons[_vm.State.Tab], WidthRequest = 26, HeightRequest = 26, Margin = 9 };
            SemanticProperties.SetDescription(mark, Titles[_vm.State.Tab]);
            Add(content, mark, 0, 2);
        }
        var border = Field(content);
        border.BackgroundColor = Color.FromArgb(tint);
        if (_vm.State.Get("filter/Состояние") == "Отменённые") border.StrokeDashArray = new() { 5, 3 };
        return border;
    }

    private static ScheduleBoard CreateBoard(ScheduleViewModel model, double height)
    {
        var board = new ScheduleBoard(model) { HeightRequest = height };
        board.Refresh(true);
        return board;
    }

    private DateTime LessonPreviewDate(DateTime fallback)
    {
        var state = _vm.State;
        var source = _vm.Request;
        if (state.Changing && state.Get("Изменить") == "Один раз" &&
            ParseDate(state.Get("Повторение"), out var occurrence)) return occurrence;

        // после выбора строки дата серии может не совпадать с открытым днём расписания
        var date = source?.Start.Date ?? fallback;
        int weekday = Array.IndexOf(Days, state.Get("День", Days[0]));
        if (weekday < 0) return date;
        if (source != null && int.TryParse(state.Get("week_day_id"), out int original) &&
            weekday + 1 == original) return date;
        return date.AddDays(weekday - ((int)date.DayOfWeek + 6) % 7);
    }

    private View Board(int count)
    {
        var mode = WillDelete ? EditorMode.DELETE : _vm.State.Adding ? EditorMode.CREATE : EditorMode.UPDATE;
        bool suspended = _vm.State.Deleting && !WillDelete;
        if (_vm.State.Deleting && _vm.Request is { EventId: not null } request &&
            _calendar.Preview(request with { Mode = mode, Cancelled = suspended || request.Cancelled }) is { } existing)
            return CreateBoard(existing, 320);
        if (!ParseDate(_vm.State.Get("Дата", Today), out var date)) date = DateTime.Today;
        string name = _vm.State.Deleting ? Value("Запись", _vm.State.Entity) : Value("Название", Value("Запись", _vm.State.Entity));
        EditorRequest item;
        if (_vm.State.Entity == Lesson)
        {
            date = LessonPreviewDate(date);
            string kind = Value("Тип", _vm.State.Deleting ? "лек." : "???");
            string owner = Value(_vm.State.OwnerKey);
            var lesson = new ScheduleLessonDto(Value("Предмет", Value("Запись")), LessonTypeNormalizer.Parse(kind),
                kind, _vm.State.TeacherOwner ? [owner] : Values("Преподаватели"),
                _vm.State.TeacherOwner ? Values("Группы") : [owner],
                Value("Аудитории").Replace("|", ", "), _vm.State.Get("Примечание"), "", true);
            var drafts = new List<EditorRequest>();
            for (int pair = FirstPair; pair < Math.Min(Pairs.Length, FirstPair + count); pair++)
            {
                string slot = Pairs[pair];
                var start = date + Clock(slot.Substring(3, 5));
                var end = date + Clock(slot.Substring(9, 5));
                drafts.Add(new(mode, EventKind.LESSON, start, end, (short)(pair + 1),
                    _vm.Request?.SemesterId, _vm.Request?.Owner, _vm.State.TeacherOwner, _vm.State.Get("Вид расписания"), lesson,
                    Cancelled: suspended));
            }
            var model = _calendar.LessonPreview(drafts, _vm.Request);
            return CreateBoard(model, 48 + model.Calendar.Rows.Count * 100);
        }
        if (_vm.State.Entity == Personal)
        {
            var state = _vm.State;
            if (state.Changing && state.Get("Изменить") == "Один раз")
            {
                if (!ParseDate(state.Get("Повторение", Today), out date)) return Text("Проверьте дату повторения.", 16);
            }
            else if (!state.Deleting && state.Get("Событие") == "Период.")
            {
                if (state.Get("Частота", Frequency[1]) == Frequency[1] && state.Items("Дни").Length == 0)
                    return Text("Выберите дни недели.", 16);
                if (_vm.Data.FirstPersonalDate() is not DateTime first)
                    return Text("В выбранном периоде нет подходящих дат.", 16);
                date = first;
            }
            var start = date + Clock(Value("Начало", "18:00"));
            var end = date + Clock(Value("Конец", "19:00"));
            if (end <= start && end.Date < DateTime.MaxValue.Date) end = end.AddDays(1);
            item = new(mode, EventKind.PERSONAL, start, end, null, null, null, false, null,
                Personal: new(0, name + (end.Date != date ? " (+24 ч.)" : ""), "", start, end), Cancelled: suspended);
        }
        else
        {
            var start = NextSignal() ?? date + Clock(Value("Время", "07:00"));
            item = new(mode, EventKind.ALARM, start, start, null, null, null, false, null, Alarm: new(0, name, start, suspended),
                Cancelled: suspended);
        }
        var stack = new VerticalStackLayout { Spacing = 4 };
        if (_vm.State.Entity == Alarm) stack.Children.Add(Text($"{name} / {item.Start:HH:mm}", 16));
        var preview = _calendar.EditorPreview(item);
        stack.Children.Add(CreateBoard(preview, 145));
        return stack;
    }

    private List<string> Values(string key)
    {
        var values = _vm.State.Items(key);
        return values.Length == 0 ? ["???"] : values.ToList();
    }

    private static TimeSpan Clock(string text) => TimeSpan.TryParseExact(text, @"hh\:mm", null, out var value)
        ? value : TimeSpan.Zero;
}
