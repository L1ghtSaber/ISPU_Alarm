using Key = ISPU_Alarm.AppCore.Interfaces.DTO.EditorFieldKeys;
using Col = ISPU_Alarm.AppCore.Interfaces.DTO.EditorRowKeys;
using Opt = ISPU_Alarm.AppCore.Interfaces.DTO.EditorOptionCodes;
using Ui = ISPU_Alarm.Resources.Strings.Editor;
using ISPU_Alarm.AppCore.Enums;
using ISPU_Alarm.Resources.Strings;
using static ISPU_Alarm.AppCore.Helpers.EditorFormats;
using ISPU_Alarm.PL.Helpers;
using static ISPU_Alarm.PL.Controls.EditorFields;
using static ISPU_Alarm.PL.Helpers.DrawableElement;
using ISPU_Alarm.AppCore.Helpers;

namespace ISPU_Alarm.PL.Views;

public partial class EditorPage
{
    private string[] Groups => _vm.NamesOf(EditorEntity.GROUP);
    private string[] Teachers => _vm.NamesOf(EditorEntity.TEACHER);
    private string[] Rooms => _vm.NamesOf(EditorEntity.ROOM);
    private string[] Subjects => _vm.NamesOf(EditorEntity.SUBJECT);
    private static readonly string[] Frequencies = Frequency;
    private static readonly string[] Sources = [Opt.Schedule, Opt.Profile, Opt.Manual];
    private static readonly string[] BasicAlarmTypes = Kinds[..3];
    private string[] AlarmTypes =>
        AlarmModeCodes.Parse(_vm.State.Get(Col.Mode)) is AlarmMode.WAKE_UP or AlarmMode.HOMEWORK
            ? Kinds : BasicAlarmTypes;
    private string[] Games => _vm.GamesList;
    private static string Today => DateTime.Today.ToString("dd.MM.yyyy");
    private static string LastDay => DateTime.Today.AddDays(6).ToString("dd.MM.yyyy");

    private void BuildForm()
    {
        if (_vm.State.Mode == EditorScope.FILTER)
        {
            _prefix = Key.Filter;
            Fold(Key.FilterRecords, EditorLabels.Entity(_vm.State.Entity), Filters, true);
            _prefix = "";
            if (_vm.State.Changing) Fold(Key.Changes, "", Changes, true);
        }
        else if (_vm.State.Mode != EditorScope.ALL)
        {
            if (!_vm.State.Adding && _vm.State.Single)
            {
                if (_vm.State.Entity == EditorEntity.DOWNLOAD) DownloadFields(false);
                else
                {
                    if (_vm.State.Entity == EditorEntity.LESSON) Placement();
                    Search(Key.Record, _vm.Records(), Common.SelectRecordHint);
                }
                if (_vm.State.Entity is EditorEntity.LESSON or EditorEntity.PERSONAL or EditorEntity.ALARM)
                {
                    if (_vm.State.Deleting)
                    {
                        var scope = Opt.Parse(Pick(Key.Action, [Opt.CancelOnce, Opt.Pause, Opt.DeleteAll]));
                        if (scope == EditorOption.PAUSE) FramedPeriod(() => Period());
                        else if (scope == EditorOption.CANCEL_ONCE) DateField(Key.Occurrence, Today);
                    }
                    else if (Switches(Key.Edit, [Opt.All, Opt.OneOccurrence]) == Opt.OneOccurrence)
                        DateField(Key.Occurrence, Today);
                }
            }
            if (!_vm.State.Deleting)
            {
                switch (_vm.State.Entity)
                {
                    case EditorEntity.TUNE: MelodyForm(); break;
                    case EditorEntity.LESSON: LessonForm(); break;
                    case EditorEntity.PERSONAL: PersonalForm(); break;
                    case EditorEntity.ALARM: AlarmForm(); break;
                    case EditorEntity.SLEEP or EditorEntity.HOMEWORK: Diary(); break;
                    default: DirectoryFields(false); break;
                }
            }
        }
        if (_vm.State.Reading && _vm.State.Entity == EditorEntity.GAME) Pick(Key.Sort, [Opt.ByDate, Opt.ByScore, Opt.ByDuration]);
        if (WillDelete) Put(Text(Warning(), 15, true));
    }

    private bool SeriesAction => _vm.State.Single && _vm.State.Entity is (EditorEntity.LESSON or EditorEntity.PERSONAL or EditorEntity.ALARM);

    private bool WillDelete => _vm.State.Deleting && (!SeriesAction ||
        _vm.State.Get(Key.Action, Opt.CancelOnce) == Opt.DeleteAll);

    private string DeleteQuestion() => _vm.State.Mode switch
    {
        EditorScope.ALL => UiMessages.DeleteAllRecords,
        EditorScope.FILTER => UiMessages.DeleteFoundRecords,
        _ when SeriesAction => UiMessages.DeleteAll,
        _ => UiMessages.DeleteRecord
    };

    private string Warning() => _vm.State.Entity switch
    {
        EditorEntity.TEACHER or EditorEntity.GROUP => UiMessages.DeleteOwnerWarning,
        EditorEntity.DOWNLOAD => UiMessages.DeleteDownloadWarning,
        EditorEntity.TUNE => UiMessages.DeleteTuneWarning,
        EditorEntity.GAME => string.Format(UiMessages.DeleteGameWarning,
            _vm.AlarmGames, _vm.GameCount),
        _ when SeriesAction => UiMessages.DeleteSeriesWarning,
        _ when _vm.State.Single => UiMessages.DeleteRecordWarning,
        _ when _vm.State.Mode == EditorScope.FILTER => UiMessages.DeleteFilteredWarning,
        _ => UiMessages.DeleteAllWarning
    };

    private void Period(bool defaults = true)
        => Put(BoundsRow(Ui.FieldFrom, Temporal(Key.From, true, defaults ? Today : ""),
            Ui.FieldThrough, Temporal(Key.Through, true, defaults ? LastDay : "")));

    private void Weekdays()
    {
        string key = _prefix + Key.Days;
        string[] days = _vm.State.Items(key);
        bool full = Days.All(days.Contains);
        Put(Text(Ui.DaysHeading, 17));
        Put(Segments(Days, day => days.Contains(day), day =>
            Change(key, string.Join("|", Days.Where(d => days.Contains(d) != (d == day)))), 14));
        Put(ActionButton(Ui.AllDays, "action_select.png",
            full ? Ui.ClearDays : Ui.ChooseDays,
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
            if (ready && key == Key.Interval && _vm.State.Entity == EditorEntity.PERSONAL && _vm.State.Single)
                RefreshPreview();
        });
        ready = true;
        Put(Row(EditorLabels.Field(title), counter));
    }

    private void Timing(bool manual = false)
    {
        if (!manual)
        {
            DateField(Key.Date, Today);
            if (Switches(Key.Event, [Opt.Once, Opt.Recurring]) == Opt.Once) return;
        }
        Fold(Key.Recurrence, EditorLabels.Summary(Read(Key.Frequency, Frequencies[1])), () =>
        {
            string value = Pick(Key.Frequency, Frequencies, Frequencies[1]);
            NumberField(Key.Interval, 1, 365);
            if (!manual && value == Frequencies[1]) Weekdays();
            if (!manual && Switches(Key.EndRule, [Opt.NoEnd, Opt.Until]) == Opt.Until)
                DateField(Key.LastDate, LastDay);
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
        string name = exception ? Key.Exceptions : Key.Pauses;
        string key = _prefix + name;
        string[] ids = _vm.State.Items(key);
        Fold(name, ids.Length == 0 ? Ui.NoneSummary : ids.Length.ToString(), () =>
        {
            var removeHint = exception ? Ui.RemoveException : Ui.RemovePause;
            foreach (string id in ids)
            {
                string previous = _prefix;
                _prefix = key + "/" + id + "/";
                FramedPeriod(() =>
                {
                    if (exception)
                    {
                        DateField(Key.Occurrence, Today);
                        if (Switches(Key.Action, [Opt.Cancel, Opt.Replace]) == Opt.Replace)
                        {
                            if (_vm.State.Entity == EditorEntity.LESSON) { PairFields(); LessonDetails(); }
                            else
                            {
                                Write(Key.Title, _vm.State.Entity == EditorEntity.ALARM ? Ui.AlarmExample : Ui.PersonalExample);
                                if (_vm.State.Entity == EditorEntity.ALARM) TimeField(Key.Time);
                                else Interval(Key.Start, Key.End);
                            }
                        }
                    }
                    else
                    {
                        if (_vm.State.Entity == EditorEntity.ALARM) Switches(Key.Scope, [Opt.ThisAlarm, Opt.All]);
                        Period();
                    }
                });
                _prefix = previous;
                var remove = Icon("action_delete.png", removeHint, 44, 9);
                remove.HorizontalOptions = LayoutOptions.Start;
                remove.Clicked += (_, _) => Change(key, string.Join("|", ids.Where(v => v != id)));
                Put(remove);
            }
            Put(AddButton(exception ? Ui.AddException : Ui.AddPause,
                () => Change(key, string.Join("|", ids.Append(Guid.NewGuid().ToString("N"))))));
        });
    }

    private Dictionary<string, string>? _termLabels;

    private Dictionary<string, string> TermLabels
    {
        get
        {
            if (_termLabels != null) return _termLabels;
            var labels = new Dictionary<string, string> { [Opt.Current] = Ui.OptionCurrent, [Opt.All] = Ui.OptionAll };
            string format = Ui.SemesterFormat, first = Ui.OptionFirstWeek, second = Ui.OptionSecondWeek;
            foreach (var term in _vm.Terms)
                labels.TryAdd(TermCode(term), string.Format(format, term.Term == 1 ? first : second,
                    term.StartYear % 100, (term.StartYear + 1) % 100));
            return _termLabels = labels;
        }
    }

    private void ScheduleFields(bool filter)
    {
        string[] terms = [Opt.Current, .. _vm.Terms.Select(TermCode)];
        string[] kinds = _vm.Categories;
        Pick(Key.Semester, filter ? [Opt.All, .. terms] : terms);
        Pick(Key.ScheduleType, filter ? [Opt.All, .. kinds] : kinds);
    }

    private void OwnerFields(bool filter = false)
    {
        string role = Pick(Key.Role, filter ? [Opt.All, Opt.Group, Opt.Teacher] : [Opt.Group, Opt.Teacher]);
        if (filter) Course(true);
        string[] choices = role switch { Opt.Teacher => Teachers, Opt.Group => Groups, _ => [.. Groups, .. Teachers] };
        Search(Key.Owner, choices, role == Opt.Teacher ? Common.TeacherExample : Common.GroupExample,
            storage: Key.OwnerPrefix + role);
    }

    private void Placement()
    {
        ScheduleFields(false);
        OwnerFields();
        Switches(Key.Week, [Opt.FirstWeek, Opt.SecondWeek]);
        Pick(Key.Day, Days, "");
        if (_vm.State.Deleting) Pick(Key.Pair, Pairs);
        else PairFields();
    }

    private void PairFields()
    {
        if (Switches(Key.Pairs, [Opt.Single, Opt.Multiple]) == Opt.Single) Pick(Key.Pair, Pairs);
        else PairRange(false);
    }

    private void PairRange(bool filter)
    {
        string[] starts = filter ? [Opt.Any, .. Pairs] : Pairs[..^1];
        string start = Read(Key.FirstPair, starts[0]);
        string[] ends = filter ? [Opt.Any, .. Pairs] : Pairs[(Array.IndexOf(Pairs, start) + 1)..];
        string end = Read(Key.LastPair, ends[0]);
        if (!ends.Contains(end)) end = ends[0];
        _vm.State.Set(_prefix + Key.LastPair, end);
        Put(BoundsRow(Ui.FieldFirstPair, ChoiceField(Key.FirstPair, starts, start, Ui.FirstPairHint),
            Ui.FieldLastPair, ChoiceField(Key.LastPair, ends, end, Ui.LastPairHint)));
    }

    private void LessonDetails()
    {
        Search(Key.Subject, Subjects, Ui.SubjectExample);
        Pick(Key.Type, Types, "", Ui.TypeExample);
        Search(Key.Rooms, Rooms, Ui.RoomExample, true);
        Write(Key.Note, Ui.NoteExample, multiline: true);
        Write(Key.Description, Ui.DescriptionExample, multiline: true);
    }

    private void LessonForm()
    {
        if (_vm.State.Adding)
        {
            ScheduleFields(false);
            OwnerFields();
        }
        if (_vm.State.TeacherOwner) Search(Key.Groups, Groups, Common.GroupExample, true);
        else Search(Key.Teachers, Teachers, Common.TeacherExample, true);
        if (_vm.State.Adding)
        {
            Switches(Key.Week, [Opt.FirstWeek, Opt.SecondWeek]);
            Pick(Key.Day, Days, "");
            PairFields();
        }
        if (_vm.Request?.Lesson is { IsRecognized: false } lesson)
        {
            var source = Text(lesson.SourceText, 16);
            Put(Row(Ui.SourceText, source));
            _updates?.Add(() => source.Text = _vm.Request?.Lesson?.SourceText ?? "");
        }
        LessonDetails();
        Periods(false);
        Periods(true);
    }

    private void PersonalForm()
    {
        Write(Key.Title, Ui.PersonalExample);
        Timing();
        Interval(Key.Start, Key.End, "18:00", "19:00");
        DurationField(Key.Duration, DurationFormat.HOURS_MINUTES, "01:00");
        Toggle(Key.Activity, true);
        Write(Key.Description, Ui.PersonalNoteExample, multiline: true);
        if (Read(Key.Event) == Opt.Recurring) { Periods(false); Periods(true); }
    }

    private void AlarmForm()
    {
        if (_vm.State.Single)
        {
            Write(Key.Title, Ui.AlarmExample, Ui.DefaultAlarm);
            var kind = AlarmModeCodes.FromDraft(Pick(Key.Type, AlarmTypes));
            Toggle(Key.Enabled, true);
            if (kind == AlarmMode.STANDALONE)
            {
                TimeField(Key.Time, "07:00");
                Timing();
            }
            else if (kind == AlarmMode.EVENT)
            {
                bool lesson = Switches(Key.AnchorKind, [Opt.Lesson, Opt.Personal]) == Opt.Lesson;
                Search(Key.Anchor, _vm.NamesOf(lesson ? EditorEntity.LESSON : EditorEntity.PERSONAL), lesson ? Ui.SubjectExample : Ui.PersonalExample);
                if (Switches(Key.Moment, [Opt.Before, Opt.At, Opt.After]) != Opt.At) DurationField(Key.Offset, DurationFormat.HOURS_MINUTES, "00:15");
            }
            else if (kind == AlarmMode.FIRST_LESSON)
            {
                if (Switches(Key.Calculation, [Opt.ProfileOffset, Opt.Manual]) == Opt.Manual) DurationField(Key.Offset, DurationFormat.HOURS_MINUTES, "01:40");
                else Calculation();
            }
            _nextSignal = Text("", 16);
            Put(Row(Ui.NextSignal, _nextSignal));
        }
        else
        {
            var source = Opt.Parse(Pick(Key.Source, Sources, _vm.Own ? Opt.Schedule : Opt.Profile));
            if (source == EditorOption.MANUAL) Write(Key.Title, Ui.AlarmExample, Ui.DefaultAlarm);
            Period();
            Weekdays();
            if (source == EditorOption.PROFILE)
            {
                Toggle(Key.Wake, true);
                Toggle(Key.Homework);
            }
            else if (source == EditorOption.SCHEDULE) Calculation();
            else
            {
                TimeField(Key.Time, "07:00");
                Timing(true);
            }
            if (source != EditorOption.MANUAL) Switches(Key.Alarms, [Opt.Dependent, Opt.Independent]);
        }
        Signal();
        Periods(false);
        if (!_vm.State.Single || Read(Key.Event) == Opt.Recurring || Read(Key.Type, Opt.Standalone) != Opt.Standalone)
            Periods(true);
    }

    private void Calculation()
    {
        var q = _vm.Profile;
        var first = _vm.FirstToday;
        Fold(Key.ProfileCalculation, first == null ? Ui.NoLessonsSummary : string.Format(Ui.CalculationSummary, first, first.Value.AddMinutes(-_vm.Advance)), () =>
        {
            Put(Row(Ui.Preparation, Text(TimeText(q.Number(Col.GetReadyMinutes)), 16)));
            Put(Row(Ui.Travel, Text(TimeText(q.Number(Col.TravelMinutes)), 16)));
            Put(Row(Ui.Extra, Text(TimeText(q.Number(Col.ExtraBeforeLessonMinutes)), 16)));
            Put(Row(Ui.Total, Text(TimeText(_vm.Advance), 16)));
        });
    }

    private void Signal()
    {
        Fold(Key.Signal, Read(Key.Sound, Opt.On) == Opt.On ? TuneLabel(true) : Ui.Muted, () =>
        {
            if (Toggle(Key.Sound, true)) MelodyPicker();
            Toggle(Key.Vibration, true);
            Toggle(Key.Flash);
        });
        Fold(Key.RepeatSignal, EditorLabels.Summary(Read(Key.Repeat, Opt.Off)), () =>
        {
            if (!Toggle(Key.Repeat)) return;
            var source = _active;
            string key = _prefix + Key.RepeatAfter;
            Put(Row(Ui.FieldInterval, Counter(_vm.State.Get(key, "05:00"), 1, 5999, Common.MinutesSecondsHint,
                v => { if (source == _active) _vm.State.Set(key, v); }, (entry, icon) => ChooseTimeAsync(entry, icon, DurationFormat.MINUTES_SECONDS, positive: true))));
            NumberField(Key.Count, 3, 30);
            DurationField(Key.Snooze, DurationFormat.MINUTES_SECONDS, "05:00");
        });
        Fold(Key.Dismiss, Read(Key.MiniGame, Opt.Off) == Opt.On ? Ui.MiniGameSummary : Ui.Normal, () =>
        {
            if (Toggle(Key.MiniGame)) Put(Row(Ui.Games, Text(string.Join("\n", Games), 16)));
        });
    }

    private void Diary()
    {
        bool sleep = _vm.State.Entity == EditorEntity.SLEEP;
        if (_vm.State.Single) DateField(sleep ? Key.WakeDate : Key.StartDate, Today);
        else
        {
            Period();
            Weekdays();
            Toggle(Key.FromProfile);
            Switches(Key.Duplicates, [Opt.Skip, Opt.Add, Opt.Replace]);
        }
        if (Switches(Key.Method, [Opt.Duration, Opt.Interval]) == Opt.Duration)
            DurationField(Key.Duration, DurationFormat.HOURS_MINUTES, sleep ? "06:30" : "01:00");
        else if (sleep) Interval(Key.FellAsleep, Key.Woke, "23:30", "06:00");
        else Interval(Key.Started, Key.Finished, "17:00", "18:00");
    }

    private void Course(bool filter) => Pick(Key.Course, filter ? [Opt.All, "1", "2", "3", "4", "5"] : ["1", "2", "3", "4", "5"]);

    private string GroupName() => _vm.State.Get(Key.Course, "1") + "-" + _vm.State.Get(Key.Group) +
        (_vm.State.Get(Key.UnitKind) == Opt.Subgroup ? _vm.State.Get(Key.Subgroup) : "");

    private void DirectoryFields(bool filter)
    {
        if (filter) Pick(Key.Usage, [Opt.All, Opt.Used, Opt.Unused]);
        if (_vm.State.Entity == EditorEntity.GROUP)
        {
            string kind = Pick(Key.UnitKind, filter ? [Opt.All, Opt.Group, Opt.Subgroup] : [Opt.Group, Opt.Subgroup]);
            Course(filter);
            Write(Key.Group, Ui.GroupNumberExample);
            if (kind != Opt.Group) Write(Key.Subgroup, Ui.SubgroupExample);
            if (!filter)
            {
                _groupName = Text(GroupName(), 16);
                Put(Row(Ui.FullGroup, _groupName));
            }
        }
        else if (_vm.State.Entity == EditorEntity.TEACHER) Write(Key.FullName, Common.TeacherExample);
        else Write(Key.Title, _vm.State.Entity == EditorEntity.ROOM ? Ui.RoomExample : Ui.SubjectExample);
        if (!filter) return;
        if (_vm.State.Entity == EditorEntity.ROOM) Write(Key.Building, Ui.BuildingExample);
        if (_vm.State.Entity is EditorEntity.ROOM or EditorEntity.TEACHER) Search(Key.Subject, Subjects, Ui.SubjectExample);
        if (_vm.State.Entity is EditorEntity.TEACHER or EditorEntity.SUBJECT) Search(Key.Group, Groups, Common.GroupExample);
        if (_vm.State.Entity == EditorEntity.SUBJECT)
        {
            Course(true);
            Search(Key.Teacher, Teachers, Common.TeacherExample);
            Pick(Key.Type, [Opt.All, .. Types]);
        }
    }

    private void DownloadFields(bool filter)
    {
        ScheduleFields(filter);
        OwnerFields(filter);
        if (!filter) { Pick(Key.Download, _vm.Records(), ""); return; }
        Period(false);
        Pick(Key.Status, [Opt.All, Opt.Success, Opt.Partial, Opt.Failed, Opt.Empty, Opt.Cancelled, Opt.Processing]);
        Pick(Key.Activity, [Opt.All, Opt.Active, Opt.Inactive]);
    }

    private void Filters()
    {
        switch (_vm.State.Entity)
        {
            case EditorEntity.DOWNLOAD: DownloadFields(true); return;
            case EditorEntity.TUNE:
                Write(Key.Title, Ui.TitlePart);
                Write(Key.File, Ui.FileName);
                Write(Key.Path, Ui.PathPart);
                Pick(Key.Usage, [Opt.All, Opt.Used, Opt.Unused]);
                return;
            case EditorEntity.TEACHER or EditorEntity.SUBJECT or EditorEntity.ROOM or EditorEntity.GROUP: DirectoryFields(true); return;
            case EditorEntity.LESSON:
                ScheduleFields(true);
                Course(true);
                Search(Key.Groups, Groups, Common.GroupExample, true);
                Search(Key.Subject, Subjects, Ui.SubjectExample);
                Fold(Key.More, "", () =>
                {
                    Search(Key.Types, Types, Ui.TypeExample, true);
                    Search(Key.Teachers, Teachers, Common.TeacherExample, true);
                    Search(Key.Rooms, Rooms, Ui.RoomExample, true);
                    Switches(Key.Week, [Opt.Both, Opt.FirstWeek, Opt.SecondWeek]);
                    Weekdays();
                    PairRange(true);
                    Period(false);
                    Pick(Key.Status, [Opt.All, Opt.Active, Opt.Cancelled]);
                    Pick(Key.Recognition, [Opt.All, Opt.Full, Opt.Partial]);
                });
                return;
        }
        Period(false);
        if (_vm.State.Entity == EditorEntity.GAME)
        {
            Pick(Key.Game, [Opt.All, .. Games]);
            Pick(Key.Purpose, [Opt.All, Opt.RegularGame, Opt.DismissAlarm]);
            Pick(Key.Outcome, [Opt.All, Opt.Won, Opt.Lost, Opt.Aborted, Opt.Incomplete]);
            Put(BoundsRow(Ui.FieldScoreFrom, ScoreField(Key.ScoreFrom, Ui.ScoreExample),
                Ui.FieldBefore, ScoreField(Key.ScoreTo, Ui.MaxScoreExample)));
            Interval(Key.LaunchFrom, Key.LaunchTo);
            Interval(Key.DurationFrom, Key.DurationTo, duration: DurationFormat.MINUTES_SECONDS);
            return;
        }
        Weekdays();
        Interval(Key.StartFrom, Key.StartTo);
        if (_vm.State.Entity != EditorEntity.ALARM)
            Interval(Key.DurationFrom, Key.DurationTo, duration: DurationFormat.HOURS_MINUTES);
        if (_vm.State.Entity is EditorEntity.SLEEP or EditorEntity.HOMEWORK)
        {
            Interval(Key.FinishFrom, Key.FinishTo);
            Pick(Key.Method, [Opt.All, Opt.Duration, Opt.Interval]);
            Pick(Key.Alarm, [Opt.All, Opt.Linked, Opt.Unlinked]);
            return;
        }
        Write(Key.Title, _vm.State.Entity == EditorEntity.ALARM ? Ui.AlarmExample : Ui.PersonalExample);
        Pick(Key.Occurrence, [Opt.All, Opt.Once, Opt.Recurring]);
        Pick(Key.Frequency, [Opt.All, .. Frequencies]);
        Pick(Key.Status, [Opt.All, Opt.Active, Opt.Disabled, Opt.Cancelled]);
        if (_vm.State.Entity != EditorEntity.ALARM) return;
        Pick(Key.Type, [Opt.All, .. Kinds]);
        foreach (string field in new[] { Key.Sound, Key.Vibration, Key.MiniGame, Key.RepeatSignal })
            Switches(field, [Opt.All, Opt.On, Opt.Off]);
    }

    private string[] ChangeFields() => _vm.State.Entity switch
    {
        EditorEntity.LESSON => [Key.Groups, Key.Subject, Key.Type, Key.Teachers, Key.Rooms, Key.Week, Key.Day, Key.Pair, Key.Note],
        EditorEntity.PERSONAL => [Key.Title, Key.Start, Key.Duration, Key.Description, Key.Activity],
        EditorEntity.TUNE => [Key.Title],
        EditorEntity.ALARM => [Key.Title, Key.Time, Key.Activity, Key.Sound, Key.Tune, Key.Vibration, Key.MiniGame, Key.RepeatSignal],
        _ => [Key.Date, Key.Start, Key.Duration]
    };

    private void Changes()
    {
        if (_vm.State.Entity == EditorEntity.TUNE)
        {
            var action = Opt.Parse(Pick(Key.Title + Key.ActionSuffix, [Opt.Keep, Opt.Set, Opt.Prefix, Opt.Suffix, Opt.Replace], label: Key.Title));
            if (action == EditorOption.REPLACE) Write(Key.Old, Ui.FindText);
            if (action != EditorOption.KEEP) Write(Key.Title, Ui.NewValue);
            return;
        }
        foreach (string field in ChangeFields())
        {
            bool set = field is Key.Groups or Key.Teachers or Key.Rooms;
            string[] options = set ? [Opt.Keep, Opt.Add, Opt.Remove, Opt.Replace, Opt.SetMembers, Opt.Clear] :
                field is Key.Subject or Key.Type or Key.Note or Key.Description ? [Opt.Keep, Opt.Set, Opt.Clear] :
                field is Key.Start or Key.Time ? [Opt.Keep, Opt.Set, Opt.Earlier, Opt.Later] : [Opt.Keep, Opt.Set];
            var action = Opt.Parse(Pick(field + Key.ActionSuffix, options, label: field));
            if (action is EditorOption.KEEP or EditorOption.CLEAR) continue;
            if (set)
            {
                string[] items = field == Key.Groups ? Groups : field == Key.Teachers ? Teachers : Rooms;
                if (action == EditorOption.REPLACE) Search(field + Key.PreviousSuffix, items, Common.SelectValueHint);
                Search(field, items, Common.SelectValueHint, action != EditorOption.REPLACE);
                continue;
            }
            switch (field)
            {
                case Key.Tune: MelodyPicker(); break;
                case Key.Subject: Search(field, Subjects, Ui.SubjectExample); break;
                case Key.Week: Switches(field, [Opt.FirstWeek, Opt.SecondWeek]); break;
                case Key.Type: Pick(field, Types); break;
                case Key.Day: Pick(field, Days, ""); break;
                case Key.Pair: Pick(field, Pairs); break;
                case Key.Start or Key.Time:
                    if (action == EditorOption.SET) TimeField(field);
                    else DurationField(Key.Shift, DurationFormat.HOURS_MINUTES);
                    break;
                case Key.Date: DateField(); break;
                case Key.Duration: DurationField(field, DurationFormat.HOURS_MINUTES); break;
                case Key.Title: Write(field, _vm.State.Entity == EditorEntity.ALARM ? Ui.AlarmExample : Ui.PersonalExample); break;
                case Key.Description: Write(field, Ui.PersonalNoteExample, multiline: true); break;
                case Key.Note: Write(field, Ui.NoteExample, multiline: true); break;
                default: Toggle(field); break;
            }
        }
    }
}
