using ISPU_Alarm.AppCore.Interfaces.Errors;
using Key = ISPU_Alarm.AppCore.Interfaces.DTO.EditorFieldKeys;
using Col = ISPU_Alarm.AppCore.Interfaces.DTO.EditorRowKeys;
using Opt = ISPU_Alarm.AppCore.Interfaces.DTO.EditorOptionCodes;
using ISPU_Alarm.AppCore.Enums;
using ISPU_Alarm.AppCore.Interfaces.DTO;
using System.Text.RegularExpressions;
using ISPU_Alarm.AppCore.Helpers;
using static ISPU_Alarm.AppCore.Helpers.EditorFormats;

namespace ISPU_Alarm.BLL.Services;

internal sealed partial class EditorService
{
    public List<string> Save()
    {
        if (_state.Reading || Plan.Count == 0) throw new AppErrorException(AppErrorCode.NO_RECORDS_TO_SAVE);
        List<string> remove = [];
        db.Transaction(() =>
        {
            foreach (var row in Plan)
            {
                if (_state.Entity == EditorEntity.TUNE && !_state.Adding)
                {
                    string path = Rows(EditorEntity.TUNE).Single(r => r.Id == row.Id)[Col.Path];
                    if (_state.Deleting || path != row[Col.Path]) remove.Add(path);
                }
                if (_state.Changing && _state.Entity == EditorEntity.ALARM && !_state.Single && _state.Get(Key.Tune + Key.ActionSuffix) == Opt.Set &&
                    new[] { Key.Title, Key.Time, Key.Activity, Key.Sound, Key.Vibration, Key.MiniGame, Key.RepeatSignal }
                        .All(key => _state.Get(key + Key.ActionSuffix, Opt.Keep) == Opt.Keep))
                {
                    db.SetMelody(row.Id, row.Number(Col.MelodyId) == 0 ? null : row.Number(Col.MelodyId));
                    continue;
                }
                if (_state.Deleting)
                {
                    if (_state.Single && _state.Entity is EditorEntity.LESSON or EditorEntity.PERSONAL or EditorEntity.ALARM && _state.Get(Key.Action) != Opt.DeleteAll)
                    {
                        if (_state.Get(Key.Action) == Opt.Pause) Pause(row.Id, Values, "");
                        else Exception(row.Id, Original(row, _state.Get(Key.Occurrence, Today)), null);
                    }
                    else Delete(row.Id);
                    continue;
                }
                int id = _state.Adding ? 0 : row.Id;
                switch (_state.Entity)
                {
                    case EditorEntity.TUNE:
                        string title = Required(row.Get(Key.Title), Key.Title);
                        if (id == 0) db.AddMelody(title, row[Col.FileName], row[Col.Path]);
                        else db.ChangeMelody(title, row[Col.FileName], row[Col.Path], id);
                        break;
                    case EditorEntity.GROUP:
                        string group = Required(row.Get(Key.Group), Key.Group);
                        string? sub = row.Get(Key.UnitKind) == Opt.Subgroup ? Required(row.Get(Key.Subgroup), Key.Subgroup) : null;
                        Unit(id, row.Get(Key.Course, "1"), group, sub);
                        break;
                    case EditorEntity.TEACHER or EditorEntity.ROOM or EditorEntity.SUBJECT:
                        string key = _state.Entity == EditorEntity.TEACHER ? Key.FullName : Key.Title;
                        string name = Required(row.Get(key), key);
                        if (id == 0) db.AddName(_state.Entity, name);
                        else db.ChangeName(_state.Entity, name, id);
                        break;
                    case EditorEntity.SLEEP or EditorEntity.HOMEWORK: SaveDiary(row, id); break;
                    default:
                        if (_state.Changing && _state.Single && _state.Get(Key.Edit) == Opt.OneOccurrence)
                        {
                            var date = _state.Get(Key.Occurrence, Today);
                            string original = Original(Rows(_state.Entity).Single(r => r.Id == id), date);
                            row[Key.Date] = date;
                            row[Key.Event] = Opt.Once;
                            if (_state.Entity == EditorEntity.ALARM) row[Key.Type] = Opt.Standalone;
                            Exception(id, original, SaveEvent(row, 0, true));
                        }
                        else SaveEvent(row, id, false);
                        break;
                }
            }
            db.ClearDraft(_state.Tab, _state.Entity);
        }, check: true);
        _state.Reset();
        return remove;
    }

    private void Delete(int id)
    {
        if (_state.Entity is EditorEntity.LESSON or EditorEntity.PERSONAL or EditorEntity.ALARM)
        {
            var replacements = db.Replacements(id);
            foreach (var r in replacements) db.DeleteEvent(r.Id);
        }
        db.DeleteRecord(_state.Entity, id);
    }

    private void SaveDiary(EditorRow r, int id)
    {
        bool sleep = _state.Entity == EditorEntity.SLEEP;
        var date = Date(_state.Single ? r.Get(sleep ? Key.WakeDate : Key.StartDate, Today) : r[Key.Date]);
        string? a = null, b = null;
        int duration;
        if (r.Get(Key.Method) == Opt.Interval)
        {
            string first = _state.Single || _state.Adding ? r.Get(sleep ? Key.FellAsleep : Key.Started, sleep ? "23:30" : "17:00") : r[Key.Start];
            string last = _state.Single || _state.Adding ? r.Get(sleep ? Key.Woke : Key.Finished, sleep ? "06:00" : "18:00") : r[Key.End];
            duration = Duration(first, last);
            var start = sleep ? date.AddMinutes(Minutes(last) - duration) : date.AddMinutes(Minutes(first));
            a = Stamp(start);
            b = Stamp(start.AddMinutes(duration));
        }
        else duration = Minutes(r.Get(Key.Duration, sleep ? "06:30" : "01:00"), 1440);
        foreach (string old in r.List(Col.Replace)) db.DeleteRecord(_state.Entity, int.Parse(old));
        if (id == 0) db.AddDiary(_state.Entity, Iso(date), a, b, duration);
        else db.ChangeDiary(_state.Entity, Iso(date), a, b, duration, id);
    }

    private int SaveEvent(EditorRow r, int id, bool replacement)
    {
        string title = _state.Entity == EditorEntity.LESSON ? r.Get(Key.Subject) : Required(r.Get(Key.Title, _state.Entity == EditorEntity.ALARM ? DefaultAlarmTitle : ""), Key.Title);
        bool enabled = r.Get(_state.Entity == EditorEntity.ALARM ? Key.Enabled : Key.Activity, Opt.On) == Opt.On;
        if (id == 0)
        {
            db.AddEvent(_state.Entity == EditorEntity.LESSON ? "lesson" : _state.Entity == EditorEntity.PERSONAL ? "personal" : "alarm", title, r.Get(Key.Description), enabled);
            id = (int)db.LastId();
        }
        else
        {
            if (_state.Entity == EditorEntity.ALARM && r.Get(Col.LostAnchor) == "1")
                db.ResetAnchor(id);
            db.ChangeEvent(title, r.Get(Key.Description), enabled, id);
        }
        if (_state.Entity == EditorEntity.LESSON) SaveLesson(r, id, replacement);
        else
        {
            db.DeleteTiming(id);
            if (_state.Entity == EditorEntity.PERSONAL || SaveAlarm(r, id)) SaveTiming(r, id);
        }
        if (!replacement && (_state.Single || _state.Adding)) SavePeriods(id, r);
        return id;
    }
    
    private SemesterDto SemesterForSave(string name)
    {
        if (name is not ("" or Opt.Current))
            return Semester(name)
                   ?? throw new AppErrorException(AppErrorCode.SELECT_SEMESTER);

        var today = DateOnly.FromDateTime(DateTime.Today);
        var (year, term) = SemesterCalendar.Identify(today);

        var period = SemesterCalendar.Describe(
            new() { StartYear = year, Term = term }, today);

        if (!period.CanDownload)
            throw new AppErrorException(AppErrorCode.NO_CURRENT_SEMESTER);

        var existing = _terms.FirstOrDefault(t =>
            t.StartYear == year && t.Term == term);

        if (existing != null) return existing;

        return period with { Id = db.GetOrCreateSemester(year, term) };
    }

    private bool SaveAlarm(EditorRow r, int id)
    {
        var mode = AlarmModeCodes.FromDraft(r.Get(Key.Type, Opt.Standalone)) ?? throw new IndexOutOfRangeException();
        bool profile = mode == AlarmMode.FIRST_LESSON && r.Get(Key.Calculation) != Opt.Manual;
        int? term = null;
        if (mode == AlarmMode.FIRST_LESSON)
        {
            if (!_state.Adding && r.ContainsKey(Col.SemesterId)) term = r.Number(Col.SemesterId);
            else if (!Own) throw new AppErrorException(AppErrorCode.OWN_SCHEDULE_MISSING);
            else term = Semester("")?.Id;
        }
        int? anchor = null;
        int offset = 0;
        if (mode == AlarmMode.EVENT)
        {
            anchor = Rows(EditorState.AnchorEntity(r)).SingleOrDefault(x => x[Col.Label] == r.Get(Key.Anchor))?.Id
                ?? throw new AppErrorException(AppErrorCode.ALARM_EVENT_REQUIRED);
            if (r.Get(Key.Moment) != Opt.At) offset = (r.Get(Key.Moment) == Opt.After ? 1 : -1) * Minutes(r.Get(Key.Offset, "00:15"));
        }
        if (mode == AlarmMode.FIRST_LESSON && !profile) offset = -Minutes(r.Get(Key.Offset, "01:40"));
        if (mode is AlarmMode.WAKE_UP or AlarmMode.HOMEWORK && !_state.Adding && !_state.Single && _state.Get(Key.Time + Key.ActionSuffix, Opt.Keep) != Opt.Keep)
            offset = Minutes(r[Key.Time]) - Profile.Number(mode == AlarmMode.WAKE_UP ? Col.WakeUpTime : Col.StartHomeworkTime);
        else if (mode is AlarmMode.WAKE_UP or AlarmMode.HOMEWORK) offset = r.Number(Col.OffsetMinutes);
        bool repeat = r.Get(Key.Repeat) == Opt.On;
        int? melody = r.Number(Col.MelodyId) == 0 ? null : r.Number(Col.MelodyId);
        if (melody != null && !Rows(EditorEntity.TUNE).Any(m => m.Id == melody)) throw new AppErrorException(AppErrorCode.MELODY_REQUIRED);
        var first = mode == AlarmMode.STANDALONE ? null : r.Get(Col.Basis, r.Get(Col.FromDate));
        var last = mode == AlarmMode.STANDALONE ? null : r.Get(Col.Basis, r.Get(Col.ThroughDate));
        int mask = mode == AlarmMode.STANDALONE ? 0 : Mask(r);
        int? days = mask == 0 ? null : mask;
        db.SaveAlarm(id, mode, term, profile, days, first, last, anchor, offset, r.Get(Key.MiniGame) == Opt.On,
            r.Get(Key.Sound, Opt.On) == Opt.On, melody, r.Get(Key.Vibration, Opt.On) == Opt.On, repeat,
            repeat ? Minutes(r.Get(Key.RepeatAfter, "05:00"), 5999) : null, repeat ? int.Parse(r.Get(Key.Count, "3")) : null,
            repeat ? Minutes(r.Get(Key.Snooze, "05:00"), 5999) : null, r.Get(Key.Flash) == Opt.On);
        return mode == AlarmMode.STANDALONE;
    }

    private void SaveTiming(EditorRow r, int id)
    {
        var date = Date(r.Get(Key.Date, Today));
        bool alarm = _state.Entity == EditorEntity.ALARM;
        string time = alarm ? r.Get(Key.Time, "07:00") : r.Get(Key.Start, "18:00");
        int start = Minutes(time);
        int? end = alarm ? null : Minutes(r.Get(Key.End, "19:00"));
        if (!alarm && r.Get(Key.Duration) != "" && Minutes(r[Key.Duration], 1440) != Duration(time, r.Get(Key.End, "19:00")))
            throw new AppErrorException(AppErrorCode.INCONSISTENT_TIMES);
        if (r.Get(Key.Event) != Opt.Recurring)
        {
            db.AddTiming(id,
                Stamp(date.AddMinutes(start)), alarm ? null : Stamp(date.AddMinutes(start + Duration(time, r.Get(Key.End, "19:00")))));
            return;
        }
        string frequency = Codes[Array.IndexOf(Frequency, r.Get(Key.Frequency, Opt.Weekly))];
        int mask = frequency == "weekly" ? Mask(r) : 0;
        if (frequency == "weekly" && mask == 0) throw new AppErrorException(AppErrorCode.CHOOSE_WEEKDAYS);
        db.AddRecurring(id, frequency, int.Parse(r.Get(Key.Interval, "1")), Iso(date), r.Get(Key.EndRule) == Opt.Until ?
            Iso(Date(r.Get(Key.LastDate, DateTime.Today.AddDays(6).ToString("dd.MM.yyyy")))) : null,
            frequency == "weekly" ? mask : null, start, end, alarm ? null : end <= start ? 1 : 0);
    }

    private void Pause(int id, EditorRow r, string key)
    {
        bool global = r.Get(key + Key.Scope) == Opt.All;
        string from = Iso(Date(r.Get(key + Key.From, Today)));
        string to = Iso(Date(r.Get(key + Key.Through, DateTime.Today.AddDays(6).ToString("dd.MM.yyyy"))));
        db.AddPause(global ? "all_alarms" : "event", global ? null : id, from, to);
    }

    private string Original(EditorRow r, string date)
    {
        var day = Date(date);
        if (_state.Entity != EditorEntity.ALARM) return Stamp(day.AddMinutes(Start(r)));
        if (DateTime.TryParse(_state.Get(Col.Occurrence), out var occurrence) && occurrence.Date == day) return Stamp(occurrence);
        if (r.Get(Key.Type) == Opt.FirstLesson && First(day) is DateTime first)
            return Stamp(first.AddMinutes(r.Get(Key.Calculation) == Opt.Manual ? -Minutes(r[Key.Offset]) : -Advance));
        if (r.Get(Key.Type) == Opt.Event)
        {
            var anchor = Rows(EditorState.AnchorEntity(r)).FirstOrDefault(x => x.Id == r.Number(Col.AnchorEventId));
            if (anchor != null) return Stamp(day.AddMinutes(Start(anchor) + r.Number(Col.OffsetMinutes)));
        }
        return Stamp(day.AddMinutes(Minutes(r.Get(Key.Time, "07:00"))));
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
        foreach (var key in r.List(Key.Pauses)) Pause(id, r, Key.Pauses + "/" + key + "/");
        var old = db.Replacements(id);
        db.ClearExceptions(id);
        foreach (var x in r.List(Key.Exceptions))
        {
            string prefix = Key.Exceptions + "/" + x + "/";
            string date = r.Get(prefix + Key.Occurrence, Today);
            int? child = null;
            if (r.Get(prefix + Key.Action) == Opt.Replace)
            {
                var copy = new EditorRow(r) { [Key.Date] = date, [Key.Event] = Opt.Once };
                foreach (var pair in r.Where(p => p.Key.StartsWith(prefix))) copy[pair.Key[prefix.Length..]] = pair.Value;
                if (_state.Entity == EditorEntity.ALARM) copy[Key.Type] = Opt.Standalone;
                if (_state.Entity == EditorEntity.PERSONAL) copy.Remove(Key.Duration);
                int existing = r.Number(prefix + Col.Replacement);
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

    private int Reference(EditorEntity entity, string name)
    {
        var existing = Rows(entity).FirstOrDefault(x => x[Col.Label] == name);
        if (existing != null) return existing.Id;
        int id = (int)db.FindReference(entity, name);
        if (id != 0) return id;
        if (entity == EditorEntity.GROUP)
        {
            var match = Regex.Match(name, @"^([1-5])-(\d+)(.*)$");
            if (!match.Success) throw new AppErrorException(AppErrorCode.INVALID_GROUP_NAME);
            Unit(0, match.Groups[1].Value, match.Groups[2].Value, match.Groups[3].Length == 0 ? null : match.Groups[3].Value);
        }
        else db.AddName(entity, name);
        return (int)db.LastId();
    }

    public IEnumerable<(EditorEntity Entity, string Name)> Missing(EditorRow r)
    {
        if (_state.Entity != EditorEntity.LESSON) yield break;
        foreach (var (entity, key) in new[] { (EditorEntity.TEACHER, Key.Teachers), (EditorEntity.ROOM, Key.Rooms), (EditorEntity.GROUP, Key.Groups), (EditorEntity.SUBJECT, Key.Subject) })
            foreach (var name in Members(r, entity, key))
                if (!Rows(entity).Any(x => x[Col.Label] == name || x[Key.Title] == name)) yield return (entity, name);
    }

    private string[] Members(EditorRow r, EditorEntity entity, string key)
    {
        var names = r.List(key);
        if ((_state.Adding || _state.Single) && entity == (r.Get(Key.Role) == Opt.Teacher ? EditorEntity.TEACHER : EditorEntity.GROUP))
        {
            string owner = Required(r.Get(Key.OwnerPrefix + r.Get(Key.Role, Opt.Group)), Key.Owner);
            return names.Append(owner).Distinct().ToArray();
        }
        return names;
    }

    private void SaveLesson(EditorRow r, int id, bool replacement)
    {
        int pair = Array.IndexOf(Pairs, r.Get(Key.Pair, Pairs[0])) + 1;
        int day = Array.IndexOf(Days, Required(r.Get(Key.Day), Key.Day)) + 1;
        int? subject = r.Get(Key.Subject) == "" ? null : Reference(EditorEntity.SUBJECT, r[Key.Subject]);
        db.SaveLesson(id, pair, day, r.Get(Key.Week) == Opt.SecondWeek ? 2 : 1, r.Get(Key.Type), subject, r.Get(Key.Note));
        var term = SemesterForSave(r.Get(Key.Semester));
        var category = _categories.Single(c => c[Col.SourceLabel].Equals(r.Get(Key.ScheduleType, Categories[0]), StringComparison.OrdinalIgnoreCase));
        var source = r.Get(Col.Source, "editor");
        bool rebuild = replacement || r.Number(Col.Term) != term.Id || r.Number(Col.Category) != category.Id ||
            r.Get(Key.Groups) != r.Get(Col.GroupsList) || r.Get(Key.Teachers) != r.Get(Col.Teachers) ||
            (_state.Single && !r.List(Key.Groups).Concat(r.List(Key.Teachers)).Contains(r.Get(Key.OwnerPrefix + r.Get(Key.Role, Opt.Group))));
        if (rebuild) db.ClearSchedule(id);
        foreach (var (entity, key, column) in new[] { (EditorEntity.TEACHER, Key.Teachers, Col.TeacherId),
            (EditorEntity.GROUP, Key.Groups, Col.AcademicUnitId), (EditorEntity.ROOM, Key.Rooms, Col.ClassroomId) })
        {
            db.ClearMembers(entity, id);
            foreach (var name in Members(r, entity, key))
                db.AddMember(entity, id, Reference(entity, name));
        }
        var owners = db.Owners(id);
        if (owners.Count == 0) throw new AppErrorException(AppErrorCode.LESSON_OWNER_REQUIRED);
        if (!rebuild) return;
        foreach (var owner in owners)
        {
            string col = owner.ContainsKey(Col.TeacherId) ? Col.TeacherId : Col.AcademicUnitId;
            long schedule = db.FindSchedule(col, term.Id, source, category.Id, owner[col]);
            if (schedule == 0)
            {
                db.AddSchedule(col, term.Id, source, category.Id, owner[col]);
                schedule = db.LastId();
            }
            db.AddScheduleLesson(schedule, id,
                replacement ? Iso(Date(r[Key.Date])) : r.GetValueOrDefault(Col.OccurrenceDate));
        }
    }
}
