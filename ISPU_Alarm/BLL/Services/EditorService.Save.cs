using ISPU_Alarm.AppCore.Interfaces.Errors;
using Key = ISPU_Alarm.AppCore.Interfaces.DTO.EditorFieldKeys;
using Col = ISPU_Alarm.AppCore.Interfaces.DTO.EditorRowKeys;
using Opt = ISPU_Alarm.AppCore.Interfaces.DTO.EditorOptionCodes;
using ISPU_Alarm.AppCore.Enums;
using ISPU_Alarm.AppCore.Interfaces.DTO;
using System.Text.RegularExpressions;
using ISPU_Alarm.AppCore.Helpers;

namespace ISPU_Alarm.BLL.Services;

internal sealed partial class EditorService
{
    public List<string> Save()
    {
        if (_state.Reading || Plan.Count == 0) throw new AppErrorException(AppErrorCode.NO_RECORDS_TO_SAVE);
        if (_built is not { } built || built.Tab != _state.Tab || built.Entity != _state.Entity ||
            built.Mode != _state.Mode || built.Revision != DataRevision || built.Values.Count != _state.Current.Values.Count ||
            built.Values.Any(x => !_state.Current.Values.TryGetValue(x.Key, out var value) || value != x.Value))
            throw new AppErrorException(AppErrorCode.EDITOR_DATA_CHANGED);
        _built = null;
        List<string> remove = [];
        db.Transaction(() =>
        {
            foreach (var row in built.Rows)
            {
                if (_state.Entity == EditorEntity.TUNE && !_state.Adding)
                {
                    string path = _melodies[row.Id].Path;
                    if (_state.Deleting || path != row[Col.Path]) remove.Add(path);
                }
                if (_state.Changing && _state.Entity == EditorEntity.ALARM && !_state.Single && _state.Get(Key.Tune + Key.ActionSuffix) == Opt.Set &&
                    new[] { Key.Title, Key.Time, Key.Activity, Key.Sound, Key.Vibration, Key.MiniGame, Key.RepeatSignal }
                        .All(key => _state.Get(key + Key.ActionSuffix, Opt.Keep) == Opt.Keep))
                {
                    db.SetMelody(row.Id, MelodyId(row));
                    continue;
                }
                if (_state.Deleting)
                {
                    if (_state.Single && _state.Entity is EditorEntity.LESSON or EditorEntity.PERSONAL or EditorEntity.ALARM && _state.Get(Key.Action) != Opt.DeleteAll)
                    {
                        if (_state.Get(Key.Action) == Opt.Pause) Pause(ToPause(row.Id, Values, ""));
                        else Exception(row.Id, Original(row, _state.Get(Key.Occurrence, Today)), null);
                    }
                    else Delete(row.Id);
                    continue;
                }
                int id = _state.Adding ? 0 : row.Id;
                switch (_state.Entity)
                {
                    case EditorEntity.TUNE:
                        db.SaveMelody(ToMelody(row, id));
                        break;
                    case EditorEntity.GROUP:
                        string group = Required(row.Get(Key.Group), Key.Group);
                        string? sub = row.Get(Key.UnitKind) == Opt.Subgroup ? Required(row.Get(Key.Subgroup), Key.Subgroup) : null;
                        Unit(id, row.Get(Key.Course, "1"), group, sub);
                        break;
                    case EditorEntity.TEACHER or EditorEntity.ROOM or EditorEntity.SUBJECT:
                        string key = _state.Entity == EditorEntity.TEACHER ? Key.FullName : Key.Title;
                        string name = Required(row.Get(key), key);
                        SaveName(_state.Entity, id, name);
                        break;
                    case EditorEntity.SLEEP or EditorEntity.HOMEWORK: SaveDiary(row, id); break;
                    default:
                        if (_state.Changing && _state.Single && _state.Get(Key.Edit) == Opt.OneOccurrence)
                        {
                            var date = _state.Get(Key.Occurrence, Today);
                            var original = Original(Rows(_state.Entity).Single(r => r.Id == id), date);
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
            foreach (var r in replacements) db.DeleteEvent(r);
        }
        db.DeleteRecord(_state.Entity, id);
    }

    private void SaveDiary(EditorRow r, int id)
    {
        var (day, a, b, duration, replaced) = ToDiary(r);
        foreach (int old in replaced) db.DeleteRecord(_state.Entity, old);
        if (_state.Entity == EditorEntity.SLEEP)
            db.SaveSleep(new SleepRecordDto
            {
                Id = id,
                Day = day,
                StartedAt = a,
                FinishedAt = b,
                DurationMinutes = duration
            });
        else
            db.SaveHomework(new HomeworkRecordDto
            {
                Id = id,
                Day = day,
                StartedAt = a,
                FinishedAt = b,
                DurationMinutes = duration
            });
    }

    private int SaveEvent(EditorRow r, int id, bool replacement)
    {
        var item = ToEvent(r, id);
        var lesson = item.Kind == EventKind.LESSON ? ToLesson(r, id, replacement) : null;
        var alarm = item.Kind == EventKind.ALARM ? ToAlarm(r, id) : null;
        var timing = item.Kind == EventKind.PERSONAL || alarm?.Mode == AlarmMode.STANDALONE
            ? ToTiming(r, id) : null;
        if (id != 0 && alarm?.LostAnchor == true) db.ResetAnchor(id);
        id = db.SaveEvent(item);
        if (lesson != null)
        {
            lesson.Id = id;
            SaveLesson(lesson, r, replacement);
        }
        else
        {
            db.DeleteTiming(id);
            if (alarm != null)
            {
                alarm.Id = id;
                StoreAlarm(alarm);
            }
            if (timing != null)
            {
                timing.EventId = id;
                db.AddTiming(timing);
            }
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

    private void Pause(EventPauseDto pause)
    {
        if (pause.ThroughDate < pause.FromDate) throw new AppInputException(AppErrorCode.INVALID_PERIOD_BOUNDS);
        db.AddPause(pause);
    }

    private DateTime Original(EditorRow r, string date)
    {
        var day = Date(date);
        if (_state.Entity != EditorEntity.ALARM)
        {
            int start = _events.TryGetValue(r.Id, out var item) && item.Lesson != null
                ? LessonStart(item) : Minutes(r[Key.Start]);
            return day.AddMinutes(start);
        }
        if (DateTime.TryParse(_state.Get(Col.Occurrence), out var occurrence) && occurrence.Date == day)
            return occurrence;
        var alarm = ToSignal(r);
        if (alarm.Mode == AlarmMode.FIRST_LESSON && First(day) is DateTime first)
            return first.AddMinutes(alarm.UseQuestionnaire ? -Advance : alarm.OffsetMinutes);
        if (alarm.Mode == AlarmMode.EVENT && alarm.AnchorEventId is int anchorId &&
            _events.TryGetValue(anchorId, out var anchor))
            return day.AddMinutes(Start(anchor) + alarm.OffsetMinutes);
        return day.AddMinutes(Minutes(r.Get(Key.Time, "07:00")));
    }

    private void Exception(int id, DateTime original, int? replacement)
    {
        var exception = new EventExceptionDto
        {
            EventId = id,
            OriginalStart = original,
            ReplacementEventId = replacement
        };
        long old = db.Replacement(id, exception.OriginalStart);
        db.SetException(exception);
        if (old > 0 && old != replacement) db.DeleteEvent(old);
    }

    private void SavePeriods(int id, EditorRow r)
    {
        db.DeletePauses(id);
        foreach (var key in r.List(Key.Pauses)) Pause(ToPause(id, r, Key.Pauses + "/" + key + "/"));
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
                child = SaveEvent(copy, old.Contains(existing) ? existing : 0, true);
                old.RemoveAll(o => o == child);
            }
            Exception(id, Original(r, date), child);
        }
        foreach (var orphan in old) db.DeleteEvent(orphan);
    }

    private int Unit(int id, string year, string name, string? sub)
    {
        if (!short.TryParse(year, out var course) || course is < 1 or > 5)
            throw new AppInputException(AppErrorCode.INVALID_GROUP_NAME);
        return db.SaveUnit(new AcademicUnitDto
        {
            Id = id, StudyYear = course, Name = name, SubNumber = sub, FullName = year + "-" + name + sub
        });
    }

    private int SaveName(EditorEntity entity, int id, string name) => entity switch
    {
        EditorEntity.TEACHER => db.SaveTeacher(new TeacherDto { Id = id, Name = name }),
        EditorEntity.SUBJECT => db.SaveSubject(new SubjectDto { Id = id, Name = name }),
        EditorEntity.ROOM => db.SaveRoom(new ClassroomDto { Id = id, Name = name }),
        _ => throw new InvalidOperationException()
    };

    private int Reference(EditorEntity entity, string name)
    {
        if (_ids[entity].TryGetValue(name, out int existing)) return existing;
        if (entity == EditorEntity.TEACHER && Rows(entity).Count(x => x[Key.Title] == name) > 1)
            throw new AppInputException(AppErrorCode.AMBIGUOUS_TARGET, name);
        if (Regex.IsMatch(name, @" / #\d+$"))
            throw new AppInputException(AppErrorCode.EDITOR_DATA_CHANGED);
        int id = checked((int)db.FindReference(entity, name));
        if (id != 0) return id;
        if (entity == EditorEntity.GROUP)
        {
            var match = Regex.Match(name, @"^([1-5])-(\d+)(.*)$");
            if (!match.Success) throw new AppErrorException(AppErrorCode.INVALID_GROUP_NAME);
            return Unit(0, match.Groups[1].Value, match.Groups[2].Value, match.Groups[3].Length == 0 ? null : match.Groups[3].Value);
        }
        return SaveName(entity, 0, name);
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

    private void SaveLesson(LessonDto lesson, EditorRow r, bool replacement)
    {
        // связи разрешаем внутри транзакции: справочники и семестр могут быть созданы при записи.
        if (r.Get(Key.Subject) != "") lesson.SubjectId = Reference(EditorEntity.SUBJECT, r[Key.Subject]);
        lesson.SemesterId = SemesterForSave(r.Get(Key.Semester)).Id;
        int[] Ids(EditorEntity entity, string key) =>
            Members(r, entity, key).Select(name => Reference(entity, name)).Distinct().ToArray();
        lesson.AcademicUnitIds = Ids(EditorEntity.GROUP, Key.Groups);
        lesson.TeacherIds = Ids(EditorEntity.TEACHER, Key.Teachers);
        lesson.ClassroomIds = Ids(EditorEntity.ROOM, Key.Rooms);
        StoreLesson(lesson, _lessons.GetValueOrDefault(lesson.Id), replacement);
    }
}
