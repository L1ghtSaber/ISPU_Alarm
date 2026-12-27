using Key = ISPU_Alarm.AppCore.Interfaces.DTO.EditorFieldKeys;
using Col = ISPU_Alarm.AppCore.Interfaces.DTO.EditorRowKeys;
using Opt = ISPU_Alarm.AppCore.Interfaces.DTO.EditorOptionCodes;
using Ui = ISPU_Alarm.Resources.Strings.Editor;
using ISPU_Alarm.AppCore.Enums;
using ISPU_Alarm.Resources.Strings;
using static ISPU_Alarm.AppCore.Helpers.EditorFormats;
using ISPU_Alarm.AppCore.Helpers;
using ISPU_Alarm.AppCore.Interfaces.DTO;
using ISPU_Alarm.PL.Controls;
using ISPU_Alarm.PL.Helpers;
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
        _vm.State.Get(_vm.State.Get(Key.Pairs) == Opt.Multiple ? Key.FirstPair : Key.Pair, Pairs[0])));

    private DateTime? NextSignal()
    {
        try { return _vm.NextSignal(); }
        catch (Exception) { return null; }
    }

    private void SyncInterval(string key)
    {
        if (!_intervalInputs.TryGetValue(Key.Start, out var first) || !_intervalInputs.TryGetValue(Key.End, out var last) ||
            !_intervalInputs.TryGetValue(Key.Duration, out var length)) return;
        bool Parse(string? text, out TimeSpan value) => TimeSpan.TryParseExact(text, @"hh\:mm", null, out value);
        if (!Parse(first.Text, out var start)) return;
        _updatingInterval = true;
        try
        {
            if (key == Key.Duration)
            {
                if (!Parse(length.Text, out var duration) && length.Text != "24:00") return;
                last.Text = TimeText(((int)start.TotalMinutes + (int)duration.TotalMinutes) % 1440);
                _vm.State.Set(Key.End, last.Text);
            }
            else if (Parse(last.Text, out var end))
            {
                length.Text = TimeText(((int)(end - start).TotalMinutes + 1439) % 1440 + 1);
                _vm.State.Set(Key.Duration, length.Text);
            }
        }
        finally { _updatingInterval = false; }
    }

    private void RefreshPreview()
    {
        if (_nextSignal != null) _nextSignal.Text = NextSignal()?.ToString("dd.MM.yyyy / HH:mm") ?? UiMessages.NoSignal;
        PreviewPanel.Children.Clear();
        Accept.IsEnabled = false;
        Operation.Text = "";
        if (PendingAudio)
        {
            CountLabel.Text = UiMessages.ConfirmAudioCheck;
            Operation.Text = Common.CheckFiles;
            Accept.IsEnabled = true;
            return;
        }
        try
        {
            _vm.Build(ChangeFields());
            int count = _vm.Plan.Count;
            string verb = _vm.State.Deleting ? Common.Delete : _vm.State.Changing ? Common.Edit : Common.Add;
            CountLabel.Text = _vm.Found == 0 ? UiMessages.NothingFound :
                _vm.State.Adding ? string.Format(UiMessages.CreateCount, count) :
                _vm.State.Changing ? string.Format(UiMessages.ChangeCount, _vm.Found, count) : string.Format(UiMessages.FoundCount, count);
            if (_vm.Skipped > 0)
                CountLabel.Text = string.Format(UiMessages.WithSkippedCount, CountLabel.Text, _vm.Skipped);
            string entity = EditorLabels.Name(_vm.State.Entity);
            Operation.Text = string.Format(Ui.OperationFormat, verb, entity, count);
            if (_vm.State.Deleting && SeriesAction)
                Operation.Text = string.Format(Ui.ActionFormat, EditorLabels.Result(_vm.State.Get(Key.Action, Opt.CancelOnce)), entity);
            bool open = _vm.State.Get(Key.Preview, _vm.State.Reading ? "1" : "0") == "1";
            PreviewPanel.Children.Add(Section(Ui.Preview, "", open, () => Change(Key.Preview, open ? "0" : "1"), preview: true));
            if (open && count > 0)
            {
                if (_vm.State.Single && _vm.State.Entity is EditorEntity.LESSON or EditorEntity.PERSONAL or EditorEntity.ALARM) PreviewPanel.Children.Add(Board(count));
                else AppendResults(0, entity);
            }
            Accept.IsEnabled = count > 0 && !_vm.State.Reading;
        }
        catch (Exception ex) { CountLabel.Text = ErrorMessages.Describe(ex); }
    }

    private void AppendResults(int start, string entity)
    {
        int end = Math.Min(start + 50, _vm.Plan.Count);
        var changes = _vm.State.Changing && !_vm.State.Single
            ? ChangeFields().Where(f => _vm.State.Get(f + Key.ActionSuffix, Opt.Keep) != Opt.Keep)
                .Select(f => (Key: f, Title: EditorLabels.Field(f))).ToArray() : [];
        var labels = _active.Labels ??= new ResultLabels(_vm.State.Entity, entity, _vm.State.Changing);
        var terms = _vm.State.Entity == EditorEntity.LESSON ? TermLabels : null;
        for (int i = start; i < end; i++) PreviewPanel.Children.Add(Result(_vm.Plan[i], labels, changes, terms));
        if (end < _vm.Plan.Count)
            PreviewPanel.Children.Add(ActionButton(Common.ShowMore, "action_add.png", Common.ShowMore, () =>
            {
                PreviewPanel.Children.RemoveAt(PreviewPanel.Children.Count - 1);
                AppendResults(end, entity);
            }));
    }

    private sealed class ResultLabels(EditorEntity kind, string entity, bool changing)
    {
        public readonly string Entity = entity;
        public readonly string Format = kind switch
        {
            EditorEntity.DOWNLOAD => Ui.DownloadCounts,
            EditorEntity.TUNE => Ui.TuneUsage,
            EditorEntity.SLEEP => Ui.SleepShort,
            EditorEntity.HOMEWORK => Ui.HomeworkShort,
            EditorEntity.ALARM => Ui.Standard,
            _ => Ui.LessonCount
        };
        public readonly string Change = changing ? Ui.ChangeFormat : "";
        public readonly string Listen = kind == EditorEntity.TUNE ? Common.Listen : "";
        public readonly string On = changing ? Ui.ResultOn : "";
        public readonly string Off = changing ? Ui.ResultOff : "";
        private readonly Dictionary<string, string>? _values = kind switch
        {
            EditorEntity.ALARM => new()
            {
                [Opt.Standalone] = Ui.ResultStandalone, [Opt.Event] = Ui.ResultEvent,
                [Opt.FirstLesson] = Ui.ResultFirstLesson, [Opt.WakeUp] = Ui.ResultWakeUp,
                [Opt.Homework] = Ui.ResultHomework, [Opt.Before] = Ui.ResultBefore,
                [Opt.At] = Ui.ResultAt, [Opt.After] = Ui.ResultAfter
            },
            EditorEntity.GAME => new()
            {
                [Opt.RegularGame] = Ui.ResultRegularGame, [Opt.DismissAlarm] = Ui.ResultDismissAlarm,
                [Opt.Won] = Ui.ResultWon, [Opt.Lost] = Ui.ResultLost, [Opt.Aborted] = Ui.ResultAborted,
                [Opt.Incomplete] = Ui.ResultIncomplete
            },
            EditorEntity.DOWNLOAD => new()
            {
                [Opt.Success] = Ui.ResultSuccess, [Opt.Partial] = Ui.ResultPartial, [Opt.Failed] = Ui.ResultFailed,
                [Opt.Empty] = Ui.ResultEmpty, [Opt.Cancelled] = Ui.ResultCancelled, [Opt.Processing] = Ui.ResultProcessing,
                [Opt.Active] = Ui.ResultActive, [Opt.Inactive] = Ui.ResultInactive
            },
            _ => null
        };

        public string Value(string code) => _values?.GetValueOrDefault(code, code) ?? code;
    }

    private View Result(EditorRow row, ResultLabels labels, (string Key, string Title)[] changes,
        Dictionary<string, string>? terms)
    {
        string title = row.Get(Key.Title, labels.Entity), detail = "", stamp = row.Get(Key.Date);
        string tint = "#EBEBEB";
        switch (_vm.State.Entity)
        {
            case EditorEntity.TUNE:
                detail = row.Get(Col.FileName);
                stamp = row.Get(Col.Path) + (row.ContainsKey(Col.Uses) ? string.Format(labels.Format, row[Col.Uses]) : "");
                break;
            case EditorEntity.LESSON:
                title = row.Get(Key.Subject);
                detail = row.Get(Key.Teachers).Replace("|", ", ") + " / " + row.Get(Key.Groups).Replace("|", ", ");
                var semester = row.Get(Key.Semester);
                stamp = $"{terms!.GetValueOrDefault(semester, semester)} / {row.Get(Key.Week)} / {row.Get(Key.Day)} / {row.Get(Key.Pair)}";
                tint = "#FFF3B8";
                break;
            case EditorEntity.PERSONAL:
                stamp += " / " + row.Get(Key.Start) + "-" + row.Get(Key.End);
                tint = "#D7F5DF";
                break;
            case EditorEntity.ALARM:
                stamp += " / " + row.Get(Key.Time);
                detail = labels.Value(row.Get(Key.Type)) + " / " + (_vm.Tunes.FirstOrDefault(m => m.Id == row.Number(Col.MelodyId))?.Get(Col.Title) ?? labels.Format);
                tint = "#FFE3C6";
                break;
            case EditorEntity.SLEEP or EditorEntity.HOMEWORK:
                bool sleep = _vm.State.Entity == EditorEntity.SLEEP;
                title = labels.Format + " / " + row.Get(Key.Duration, sleep ? "06:30" : "01:00");
                if (_vm.State.Single && !_vm.State.Deleting) stamp = row.Get(sleep ? Key.WakeDate : Key.StartDate, Today);
                if (row.Get(Key.Method) == Opt.Interval)
                    stamp += " / " + (sleep ? row.Get(Key.FellAsleep, "23:30") + "-" + row.Get(Key.Woke, "06:00")
                        : row.Get(Key.Started, "17:00") + "-" + row.Get(Key.Finished, "18:00"));
                tint = sleep ? "#DEE7FF" : "#D4F2EF";
                break;
            case EditorEntity.GAME:
                stamp += " / " + row[Key.Start] + " / " + labels.Value(row[Key.Purpose]);
                detail = labels.Value(row[Key.Outcome]) + " / " + row[Key.Duration] + " / " + row.Get(Col.Score);
                tint = "#EDE1FF";
                break;
            case EditorEntity.DOWNLOAD:
                stamp = row[Col.FetchedAt] + " / " + labels.Value(row[Key.Status]) + " / " + labels.Value(row[Key.Activity]);
                detail = string.Format(labels.Format, row[Col.PageCount], row[Col.LessonCount], row[Col.FullCount], row[Col.PartialCount]);
                break;
            default:
                if (!_vm.State.Deleting && !_vm.State.Reading) title = _vm.State.Entity switch
                {
                    EditorEntity.TEACHER => Value(Key.FullName), EditorEntity.GROUP => GroupName(), _ => Value(Key.Title)
                };
                if (!_vm.State.Adding) detail = string.Format(labels.Format, _vm.RelatedCount(row));
                break;
        }
        var lines = new VerticalStackLayout { Spacing = 2, Padding = new Thickness(8, 6) };
        if (detail.Length > 0) lines.Children.Add(Text(detail, 12));
        if (stamp.Length > 0) lines.Children.Add(Text(stamp, 13));
        var main = Text(title, 16);
        main.FontAttributes = FontAttributes.Bold;
        lines.Children.Add(main);
        if (_vm.State.Entity == EditorEntity.TUNE) lines.Children.Add(PlayButton(row[Col.Path], labels.Listen));
        foreach (var (field, caption) in changes)
        {
            string value = row.Get(field);
            if (field is Key.Activity or Key.Sound or Key.Vibration or Key.MiniGame or Key.RepeatSignal)
                value = value switch { Opt.On => labels.On, Opt.Off => labels.Off, _ => value };
            lines.Children.Add(Text(string.Format(labels.Change, caption, value.Replace("|", ", ")), 13));
        }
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
        if (_vm.State.Get(Key.Filter + Key.Status) == Opt.Cancelled) border.StrokeDashArray = new() { 5, 3 };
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
        if (state.Changing && state.Get(Key.Edit) == Opt.OneOccurrence &&
            ParseDate(state.Get(Key.Occurrence), out var occurrence)) return occurrence;

        // после выбора строки дата серии может не совпадать с открытым днём расписания
        var date = source?.Start.Date ?? fallback;
        int weekday = Array.IndexOf(Days, state.Get(Key.Day, Days[0]));
        if (weekday < 0) return date;
        if (source != null && int.TryParse(state.Get(Col.WeekDayId), out int original) &&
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
        if (!ParseDate(_vm.State.Get(Key.Date, Today), out var date)) date = DateTime.Today;
        string name = _vm.State.Deleting ? Value(Key.Record, EditorLabels.Name(_vm.State.Entity)) : Value(Key.Title, Value(Key.Record, EditorLabels.Name(_vm.State.Entity)));
        EditorRequest item;
        if (_vm.State.Entity == EditorEntity.LESSON)
        {
            date = LessonPreviewDate(date);
            string kind = Value(Key.Type, _vm.State.Deleting ? Types[0] : "???");
            string owner = Value(_vm.State.OwnerKey);
            var lesson = new ScheduleLessonDto(Value(Key.Subject, Value(Key.Record)), LessonTypeNormalizer.Parse(kind),
                kind, _vm.State.TeacherOwner ? [owner] : Values(Key.Teachers),
                _vm.State.TeacherOwner ? Values(Key.Groups) : [owner],
                Value(Key.Rooms).Replace("|", ", "), _vm.State.Get(Key.Note), "", true);
            var drafts = new List<EditorRequest>();
            for (int pair = FirstPair; pair < Math.Min(Pairs.Length, FirstPair + count); pair++)
            {
                var slot = _vm.Slots[pair];
                var start = date + slot.StartTime;
                var end = date + slot.EndTime;
                drafts.Add(new(mode, EventKind.LESSON, start, end, (short)(pair + 1),
                    _vm.Request?.SemesterId, _vm.Request?.Owner, _vm.State.TeacherOwner, _vm.State.Get(Key.ScheduleType), lesson,
                    Cancelled: suspended));
            }
            var model = _calendar.LessonPreview(drafts, _vm.Request);
            return CreateBoard(model, 48 + model.Calendar.Rows.Count * 100);
        }
        if (_vm.State.Entity == EditorEntity.PERSONAL)
        {
            var state = _vm.State;
            if (state.Changing && state.Get(Key.Edit) == Opt.OneOccurrence)
            {
                if (!ParseDate(state.Get(Key.Occurrence, Today), out date)) return Text(UiMessages.CheckRepeatDate, 16);
            }
            else if (!state.Deleting && state.Get(Key.Event) == Opt.Recurring)
            {
                if (state.Get(Key.Frequency, Frequency[1]) == Frequency[1] && state.Items(Key.Days).Length == 0)
                    return Text(UiMessages.ChooseWeekdays, 16);
                if (_vm.FirstPersonalDate() is not DateTime first)
                    return Text(UiMessages.NoMatchingDates, 16);
                date = first;
            }
            var start = date + Clock(Value(Key.Start, "18:00"));
            var end = date + Clock(Value(Key.End, "19:00"));
            if (end <= start && end.Date < DateTime.MaxValue.Date) end = end.AddDays(1);
            item = new(mode, EventKind.PERSONAL, start, end, null, null, null, false, null,
                Personal: new(0, name + (end.Date != date ? Ui.Overnight : ""), "", start, end), Cancelled: suspended);
        }
        else
        {
            var start = NextSignal() ?? date + Clock(Value(Key.Time, "07:00"));
            item = new(mode, EventKind.ALARM, start, start, null, null, null, false, null, Alarm: new(0, name, start, suspended),
                Cancelled: suspended);
        }
        var stack = new VerticalStackLayout { Spacing = 4 };
        if (_vm.State.Entity == EditorEntity.ALARM) stack.Children.Add(Text($"{name} / {item.Start:HH:mm}", 16));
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
