using ISPU_Alarm.AppCore.Interfaces.Errors;
using Key = ISPU_Alarm.AppCore.Interfaces.DTO.EditorFieldKeys;
using Col = ISPU_Alarm.AppCore.Interfaces.DTO.EditorRowKeys;
using Opt = ISPU_Alarm.AppCore.Interfaces.DTO.EditorOptionCodes;
using ISPU_Alarm.AppCore.Enums;
using ISPU_Alarm.AppCore.Interfaces.DTO;
using System.Globalization;
using ISPU_Alarm.AppCore.Helpers;
using static ISPU_Alarm.AppCore.Helpers.EditorFormats;

namespace ISPU_Alarm.BLL.Services;

internal sealed partial class EditorService
{
    // на границе формы сохраняем прежние ключи и формат черновиков.
    // методы преобразования не записывают данные в репозиторий.
    private static EditorRow ToRow(MelodyDto m) => Form(m.Id, (Key.Title, m.Title),
        (Col.Title, m.Title), (Key.File, m.FileName), (Col.FileName, m.FileName),
        (Col.Path, m.Path), (Key.Path, m.Path), (Col.Uses, m.Uses));

    private static EditorRow DiaryRow(int id, DateOnly day, DateTime? start, DateTime? end, int duration, int? session)
        => Form(id, (Col.Day, day), (Col.StartedAt, start), (Col.FinishedAt, end),
            (Col.DurationMinutes, duration), (Col.SessionId, session));

    private static MelodyDto ToMelody(EditorRow row, int id) => new()
    {
        Id = id,
        Title = Required(row.Get(Key.Title), Key.Title),
        FileName = row[Col.FileName],
        Path = row[Col.Path]
    };

    private static int? MelodyId(EditorRow row)
    {
        var value = row.Get(Col.MelodyId);
        if (value is "" or "0") return null;
        if (!int.TryParse(value, out int id) || id <= 0)
            throw new AppErrorException(AppErrorCode.MELODY_REQUIRED);
        return id;
    }

    private int Mask(EditorRow row)
    {
        var days = row.List(Key.Days);
        int mask = 0;
        for (int i = 0; i < Days.Length; i++)
            if (days.Contains(Days[i])) mask |= 1 << i;
        return mask;
    }

    private static DateOnly FormDate(string value) => DateOnly.FromDateTime(Date(value));

    private static DateOnly? ReadDate(string? text) => string.IsNullOrEmpty(text)
        ? null : DateOnly.ParseExact(text, "yyyy-MM-dd", CultureInfo.InvariantCulture);

    private EventTimingDto ToRecurrence(EditorRow row, DateOnly first)
    {
        int index = Array.IndexOf(Frequency, row.Get(Key.Frequency, Opt.Weekly));
        if (index < 0 || !int.TryParse(row.Get(Key.Interval, "1"), out int step) || step < 1)
            throw new AppErrorException(AppErrorCode.INVALID_INTERVAL);
        return new EventTimingDto
        {
            Frequency = Codes[index],
            Interval = step,
            StartDate = first,
            UntilDate = row.Get(Key.EndRule) == Opt.Until
                ? FormDate(row.Get(Key.LastDate, DateTime.Today.AddDays(6).ToString("dd.MM.yyyy"))) : null,
            DaysOfWeek = Codes[index] == "weekly" ? Mask(row) : null
        };
    }

    private static EventPauseDto ToPause(int id, EditorRow row, string prefix) => new()
    {
        EventId = row.Get(prefix + Key.Scope) == Opt.All ? null : id,
        FromDate = FormDate(row.Get(prefix + Key.From, Today)),
        ThroughDate = FormDate(row.Get(prefix + Key.Through, DateTime.Today.AddDays(6).ToString("dd.MM.yyyy")))
    };

    private static (EventPauseDto[] Pauses, HashSet<DateOnly> Exceptions) DraftPeriods(EditorRow row)
        => (row.List(Key.Pauses).Select(id => ToPause(row.Id, row, Key.Pauses + "/" + id + "/")).ToArray(),
            row.List(Key.Exceptions).Select(id => FormDate(row.Get(Key.Exceptions + "/" + id + "/" + Key.Occurrence, Today))).ToHashSet());

    // для предпросмотра сигнала достаточно режима, привязки и ограничений по датам.
    private AlarmDto ToSignal(EditorRow row)
    {
        var mode = AlarmModeCodes.FromDraft(row.Get(Key.Type, Opt.Standalone))
            ?? throw new AppErrorException(AppErrorCode.EDITOR_DATA_CHANGED);
        var alarm = new AlarmDto { Mode = mode };
        if (mode == AlarmMode.STANDALONE) return alarm;
        alarm.FromDate = ReadDate(row.Get(Col.Basis, row.Get(Col.FromDate)));
        alarm.ThroughDate = ReadDate(row.Get(Col.Basis, row.Get(Col.ThroughDate)));
        int mask = row.ContainsKey(Key.Days) ? Mask(row) : row.Number(Col.DaysOfWeek);
        alarm.DaysOfWeek = mask == 0 ? null : mask;
        if (mode == AlarmMode.EVENT)
        {
            if (_anchorIds.TryGetValue((EditorState.AnchorEntity(row), row.Get(Key.Anchor)), out int anchor))
                alarm.AnchorEventId = anchor;
            if (row.Get(Key.Moment) != Opt.At)
                alarm.OffsetMinutes = Minutes(row.Get(Key.Offset, "00:15")) * (row.Get(Key.Moment) == Opt.After ? 1 : -1);
        }
        else if (mode == AlarmMode.FIRST_LESSON)
        {
            alarm.UseQuestionnaire = row.Get(Key.Calculation) != Opt.Manual;
            if (!alarm.UseQuestionnaire) alarm.OffsetMinutes = -Minutes(row.Get(Key.Offset, "01:40"));
        }
        else alarm.OffsetMinutes = row.Number(Col.OffsetMinutes);
        return alarm;
    }

    private (DateOnly Day, DateTime? Start, DateTime? End, int Duration, int[] Replaced) ToDiary(EditorRow r)
    {
        bool sleep = _state.Entity == EditorEntity.SLEEP;
        var date = Date(_state.Single ? r.Get(sleep ? Key.WakeDate : Key.StartDate, Today) : r[Key.Date]);
        DateTime? a = null, b = null;
        int duration;
        if (r.Get(Key.Method) == Opt.Interval)
        {
            string first = _state.Single || _state.Adding ? r.Get(sleep ? Key.FellAsleep : Key.Started, sleep ? "23:30" : "17:00") : r[Key.Start];
            string last = _state.Single || _state.Adding ? r.Get(sleep ? Key.Woke : Key.Finished, sleep ? "06:00" : "18:00") : r[Key.End];
            duration = Duration(first, last);
            var start = sleep ? date.AddMinutes(Minutes(last) - duration) : date.AddMinutes(Minutes(first));
            a = start;
            b = start.AddMinutes(duration);
        }
        else duration = Minutes(r.Get(Key.Duration, sleep ? "06:30" : "01:00"), 1440);
        return (DateOnly.FromDateTime(date), a, b, duration, r.List(Col.Replace).Select(int.Parse).ToArray());
    }

    private UserEventDto ToEvent(EditorRow r, int id)
    {
        string title = _state.Entity == EditorEntity.LESSON ? r.Get(Key.Subject)
            : Required(r.Get(Key.Title, _state.Entity == EditorEntity.ALARM ? DefaultAlarmTitle : ""), Key.Title);
        bool enabled = r.Get(_state.Entity == EditorEntity.ALARM ? Key.Enabled : Key.Activity, Opt.On) == Opt.On;
        var kind = _state.Entity switch
        {
            EditorEntity.LESSON => EventKind.LESSON,
            EditorEntity.PERSONAL => EventKind.PERSONAL,
            EditorEntity.ALARM => EventKind.ALARM,
            _ => throw new InvalidOperationException()
        };
        return new UserEventDto
        {
            Id = id,
            Kind = kind,
            Title = title,
            Description = r.Get(Key.Description),
            Enabled = enabled
        };
    }

    private AlarmDto ToAlarm(EditorRow r, int id)
    {
        var alarm = ToSignal(r);
        alarm.Id = id;
        alarm.LostAnchor = r.Get(Col.LostAnchor) == "1";
        if (alarm.Mode == AlarmMode.FIRST_LESSON)
        {
            if (!_state.Adding && r.ContainsKey(Col.SemesterId)) alarm.SemesterId = r.Number(Col.SemesterId);
            else if (!Own) throw new AppErrorException(AppErrorCode.OWN_SCHEDULE_MISSING);
            else alarm.SemesterId = Semester("")?.Id;
        }
        if (alarm.Mode == AlarmMode.EVENT && alarm.AnchorEventId == null)
            throw new AppErrorException(AppErrorCode.ALARM_EVENT_REQUIRED);
        if (alarm.Mode is AlarmMode.WAKE_UP or AlarmMode.HOMEWORK && !_state.Adding && !_state.Single &&
            _state.Get(Key.Time + Key.ActionSuffix, Opt.Keep) != Opt.Keep)
            alarm.OffsetMinutes = Minutes(r[Key.Time]) - (alarm.Mode == AlarmMode.WAKE_UP ? WakeMinutes : HomeworkMinutes);
        alarm.MelodyId = MelodyId(r);
        if (alarm.MelodyId is int melody && !_melodies.ContainsKey(melody))
            throw new AppErrorException(AppErrorCode.MELODY_REQUIRED);
        alarm.GameEnabled = r.Get(Key.MiniGame) == Opt.On;
        alarm.SoundEnabled = r.Get(Key.Sound, Opt.On) == Opt.On;
        alarm.VibrationEnabled = r.Get(Key.Vibration, Opt.On) == Opt.On;
        alarm.FlashlightBlink = r.Get(Key.Flash) == Opt.On;
        alarm.RepeatEnabled = r.Get(Key.Repeat) == Opt.On;
        if (alarm.RepeatEnabled)
        {
            alarm.RepeatIntervalSeconds = Minutes(r.Get(Key.RepeatAfter, "05:00"), 5999);
            alarm.RepeatMaxCount = int.Parse(r.Get(Key.Count, "3"));
            alarm.SnoozeSeconds = Minutes(r.Get(Key.Snooze, "05:00"), 5999);
        }
        return alarm;
    }

    private EventTimingDto ToTiming(EditorRow r, int id)
    {
        var date = Date(r.Get(Key.Date, Today));
        bool alarm = _state.Entity == EditorEntity.ALARM;
        string time = alarm ? r.Get(Key.Time, "07:00") : r.Get(Key.Start, "18:00");
        int start = Minutes(time);
        int? end = alarm ? null : Minutes(r.Get(Key.End, "19:00"));
        if (!alarm && r.Get(Key.Duration) != "" && Minutes(r[Key.Duration], 1440) != Duration(time, r.Get(Key.End, "19:00")))
            throw new AppErrorException(AppErrorCode.INCONSISTENT_TIMES);
        var timing = r.Get(Key.Event) == Opt.Recurring
            ? ToRecurrence(r, DateOnly.FromDateTime(date)) : new EventTimingDto();
        timing.EventId = id;
        timing.TimeZone = _zones.GetValueOrDefault(id, "local");
        if (timing.Frequency == null)
        {
            timing.OneTimeStart = date.AddMinutes(start);
            timing.OneTimeEnd = alarm ? null : date.AddMinutes(start + Duration(time, r.Get(Key.End, "19:00")));
        }
        else
        {
            if (timing.Frequency == "weekly" && timing.DaysOfWeek == 0)
                throw new AppErrorException(AppErrorCode.CHOOSE_WEEKDAYS);
            timing.StartMinutes = start;
            timing.EndMinutes = end;
            timing.EndDayOffset = alarm ? null : end <= start ? 1 : 0;
        }
        return timing;
    }

    private LessonDto ToLesson(EditorRow r, int id, bool replacement)
    {
        short pair = (short)(Array.IndexOf(Pairs, r.Get(Key.Pair, Pairs[0])) + 1);
        short day = (short)(Array.IndexOf(Days, Required(r.Get(Key.Day), Key.Day)) + 1);
        if (day == 0 || pair == 0) throw new AppInputException(AppErrorCode.INVALID_LESSON_TIMES);
        var category = _categories.Single(c => c.SourceLabel.Equals(r.Get(Key.ScheduleType, Categories[0]), StringComparison.OrdinalIgnoreCase));
        var type = _types.Values.FirstOrDefault(t => t.Name == r.Get(Key.Type));
        if (type == null && r.Get(Key.Type).Length != 0)
            throw new AppInputException(AppErrorCode.EDITOR_DATA_CHANGED);
        var before = _lessons.GetValueOrDefault(id);
        return new LessonDto
        {
            Id = id,
            TimeslotId = pair,
            WeekDayId = day,
            WeekNumber = (short)(r.Get(Key.Week) == Opt.SecondWeek ? 2 : 1),
            LessonTypeId = type?.Id,
            Note = r.Get(Key.Note),
            ScheduleTypeId = category.Id,
            OccurrenceDate = replacement ? DateOnly.FromDateTime(Date(r[Key.Date])) : before?.OccurrenceDate,
            Source = before?.Source ?? r.Get(Col.Source, "editor"),
            IsPartial = before?.IsPartial ?? false
        };
    }
}
