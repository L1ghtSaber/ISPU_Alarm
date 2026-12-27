using ISPU_Alarm.AppCore.Interfaces.Errors;
using ISPU_Alarm.AppCore.Enums;
using Microsoft.Data.Sqlite;
using ISPU_Alarm.AppCore.Interfaces.DTO;
using ISPU_Alarm.AppCore.Interfaces.Repository;
using ISPU_Alarm.AppCore.Helpers;

namespace ISPU_Alarm.DAL.Repositories;

internal sealed partial class EditorRepository(string connectionString) : IEditorRepository, IDisposable
{
    private readonly SqliteConnection _db = new(connectionString);
    private SqliteTransaction? _transaction;
    private long? _version;

    public bool IsSnapshotCurrent() => _version.HasValue &&
        _db.State == System.Data.ConnectionState.Open && Scalar("pragma data_version") == _version;

    private SqliteCommand Command(string sql, object?[] args)
    {
        if (_db.State != System.Data.ConnectionState.Open) _db.Open();
        var cmd = _db.CreateCommand();
        cmd.Transaction = _transaction;
        cmd.CommandText = sql;
        for (int i = 0; i < args.Length; i++) cmd.Parameters.AddWithValue("$" + i, args[i] ?? DBNull.Value);
        return cmd;
    }

    private long Scalar(string sql, params object?[] args)
    {
        using var cmd = Command(sql, args);
        var value = cmd.ExecuteScalar();
        return value is null or DBNull ? 0 : Convert.ToInt64(value);
    }

    private void Execute(string sql, params object?[] args)
    {
        using var cmd = Command(sql, args);
        cmd.ExecuteNonQuery();
    }

    public void Transaction(Action body, bool snapshot = false, bool check = false)
    {
        if (_db.State != System.Data.ConnectionState.Open) _db.Open();
        using var tx = _db.BeginTransaction(deferred: snapshot);
        _transaction = tx;
        try
        {
            long version = Scalar("pragma data_version");
            if (check && version != _version)
                throw new AppErrorException(AppErrorCode.EDITOR_DATA_CHANGED);
            // свои записи не меняют data_version, черновики не влияют на списки
            if (snapshot || check) _version = null;
            body();
            tx.Commit();
            if (snapshot) _version = version;
        }
        finally { _transaction = null; }
    }

    public void SaveState(int action, EditorEntity entity, EditorScope mode) =>
        Execute("insert or replace into EditorState values(1,$0,$1,$2)", action, entity.Code(), mode.Code());

    public void SaveDraft(int action, EditorEntity entity, EditorScope mode, string json) =>
        Execute("""
                    insert or replace into EditorDraft(action,entity,mode,state_json) values($0,$1,$2,$3)
                    """, action, entity.Code(), mode.Code(), json);

    private static string Table(EditorEntity entity) => entity switch
    {
        EditorEntity.TUNE => "Melody", EditorEntity.GROUP => "AcademicUnit", EditorEntity.SUBJECT => "Subject", EditorEntity.ROOM => "Classroom", EditorEntity.TEACHER => "Teacher",
        EditorEntity.SLEEP => "SleepRecord", EditorEntity.HOMEWORK => "HomeworkRecord", EditorEntity.GAME => "AllGameRecord", EditorEntity.DOWNLOAD => "RAW_ScheduleImport",
        EditorEntity.LESSON or EditorEntity.ALARM or EditorEntity.PERSONAL => "UserEvent", _ => throw new InvalidOperationException()
    };

    private static string Column(EditorEntity entity) => entity switch
    {
        EditorEntity.SLEEP => "sleep_date", EditorEntity.HOMEWORK => "homework_date", EditorEntity.GROUP => "academic_unit_id",
        EditorEntity.TEACHER => "teacher_id", EditorEntity.ROOM => "classroom_id", _ => throw new InvalidOperationException()
    };
    
    public int GetOrCreateSemester(int startYear, int term) =>
        checked((int)Scalar("""
                            insert into Semester(start_year, term) values($0, $1)
                            on conflict(start_year, term) do update set term=excluded.term
                            returning id
                            """, startYear, term));

    private static string NameColumn(EditorEntity entity) => entity == EditorEntity.GROUP ? "full_name" : "name";

    public void SetMelody(int alarmId, int? melodyId) =>
        Execute("update Alarm set melody_id=$0 where id=$1", melodyId, alarmId);

    public void SaveMelody(MelodyDto item)
    {
        if (item.Id == 0)
            Execute("insert into Melody(title,file_name,path) values($0,$1,$2)", item.Title, item.FileName, item.Path);
        else
            Execute("update Melody set title=$0,file_name=$1,path=$2 where id=$3", item.Title, item.FileName, item.Path, item.Id);
    }

    public int SaveTeacher(TeacherDto teacher) => SaveName(EditorEntity.TEACHER, teacher.Id, teacher.Name!);
    public int SaveSubject(SubjectDto subject) => SaveName(EditorEntity.SUBJECT, subject.Id, subject.Name);
    public int SaveRoom(ClassroomDto room) => SaveName(EditorEntity.ROOM, room.Id, room.Name);

    private int SaveName(EditorEntity entity, int id, string name)
    {
        if (id == 0) return checked((int)Scalar($"insert into {Table(entity)}(name) values($0) returning id", name));
        Execute($"update {Table(entity)} set name=$0 where id=$1", name, id);
        return id;
    }

    public void ClearDraft(int action, EditorEntity entity) =>
        Execute("delete from EditorDraft where action=$0 and entity=$1", action, entity.Code());

    public void DeleteEvent(long id) =>
        Execute("delete from UserEvent where id=$0", id);

    public void DeleteRecord(EditorEntity entity, int id) =>
        Execute($"delete from {Table(entity)} where id=$0", id);

    public void SaveSleep(SleepRecordDto x) =>
        SaveDiary(EditorEntity.SLEEP, x.Id, x.Day, x.StartedAt, x.FinishedAt, x.DurationMinutes);

    public void SaveHomework(HomeworkRecordDto x) =>
        SaveDiary(EditorEntity.HOMEWORK, x.Id, x.Day, x.StartedAt, x.FinishedAt, x.DurationMinutes);

    private void SaveDiary(EditorEntity entity, int id, DateOnly day, DateTime? start, DateTime? end, int duration)
    {
        if (id == 0)
            Execute($"insert into {Table(entity)}({Column(entity)},started_at,finished_at,duration_minutes) values($0,$1,$2,$3)",
                Iso(day), Stamp(start), Stamp(end), duration);
        else
            Execute($"update {Table(entity)} set {Column(entity)}=$0,started_at=$1,finished_at=$2,duration_minutes=$3,updated_at=current_timestamp where id=$4",
                Iso(day), Stamp(start), Stamp(end), duration, id);
    }

    public int SaveEvent(UserEventDto item)
    {
        var kind = item.Kind.ToString().ToLowerInvariant();
        if (item.Id == 0)
            return checked((int)Scalar("insert into UserEvent(kind,title,description,enabled) values($0,$1,$2,$3) returning id",
                kind, item.Title, item.Description, item.Enabled));
        if (Scalar("update UserEvent set title=$0,description=$1,enabled=$2,updated_at=current_timestamp where id=$3 and kind=$4 returning id",
                item.Title, item.Description, item.Enabled, item.Id, kind) != item.Id)
            throw new AppErrorException(AppErrorCode.EDITOR_DATA_CHANGED);
        return item.Id;
    }

    public void ResetAnchor(int id) =>
        Execute("update Alarm set mode='standalone',lost_anchor=0 where id=$0", id);

    public void DeleteTiming(int id) =>
        Execute("delete from EventTiming where event_id=$0", id);

    public void SaveAlarm(AlarmDto x) =>
        Execute("""
            insert into Alarm(id,mode,semester_id,use_questionnaire,days_of_week,from_date,through_date,anchor_event_id,offset_minutes,
                game_enabled,sound_enabled,melody_id,vibration_enabled,repeat_enabled,repeat_interval_seconds,repeat_max_count,snooze_seconds,flashlight_blink)
            values($0,$1,$2,$3,$4,nullif($5,''),nullif($6,''),$7,$8,$9,$10,$11,$12,$13,$14,$15,$16,$17)
            on conflict(id) do update set mode=excluded.mode,semester_id=excluded.semester_id,use_questionnaire=excluded.use_questionnaire,
                days_of_week=excluded.days_of_week,from_date=excluded.from_date,through_date=excluded.through_date,
                anchor_event_id=excluded.anchor_event_id,lost_anchor=0,offset_minutes=excluded.offset_minutes,game_enabled=excluded.game_enabled,
                sound_enabled=excluded.sound_enabled,melody_id=excluded.melody_id,vibration_enabled=excluded.vibration_enabled,
                repeat_enabled=excluded.repeat_enabled,repeat_interval_seconds=excluded.repeat_interval_seconds,
                repeat_max_count=excluded.repeat_max_count,snooze_seconds=excluded.snooze_seconds,flashlight_blink=excluded.flashlight_blink
            """, x.Id, x.Mode.Code(), x.SemesterId, x.UseQuestionnaire, x.DaysOfWeek, Iso(x.FromDate),
            Iso(x.ThroughDate), x.AnchorEventId, x.OffsetMinutes, x.GameEnabled, x.SoundEnabled, x.MelodyId,
            x.VibrationEnabled, x.RepeatEnabled, x.RepeatIntervalSeconds, x.RepeatMaxCount, x.SnoozeSeconds, x.FlashlightBlink);

    public void AddTiming(EventTimingDto x) =>
        Execute("""
            insert into EventTiming(event_id,time_zone,is_recurring,one_time_start,one_time_end,
                rec_frequency,rec_interval,rec_start_date,rec_until_date,days_of_week,rec_start_time,rec_end_time,end_day_offset)
            values($0,$1,$2,$3,$4,$5,$6,$7,$8,$9,$10,$11,$12)
            """, x.EventId, x.TimeZone, x.Frequency != null, Stamp(x.OneTimeStart), Stamp(x.OneTimeEnd),
            x.Frequency, x.Interval, Iso(x.StartDate), Iso(x.UntilDate), x.DaysOfWeek, x.StartMinutes, x.EndMinutes, x.EndDayOffset);

    public void AddPause(EventPauseDto x) =>
        Execute("""
            insert into EventPause(scope,event_id,from_date,through_date)
            select $0,$1,$2,$3 where not exists(select 1 from EventPause where scope=$0 and event_id is $1 and from_date=$2 and through_date=$3)
            """, x.EventId.HasValue ? "event" : "all_alarms", x.EventId, Iso(x.FromDate), Iso(x.ThroughDate));

    public long Replacement(int id, DateTime start) =>
        Scalar("select replacement_event_id from EventException where event_id=$0 and original_start=$1", id, Stamp(start));

    public void SetException(EventExceptionDto x) =>
        Execute("insert or replace into EventException values($0,$1,$2,$3)", x.EventId, Stamp(x.OriginalStart),
            x.ReplacementEventId.HasValue ? "replace" : "skip", x.ReplacementEventId);

    public void DeletePauses(int id) =>
        Execute("delete from EventPause where event_id=$0", id);

    public void ClearExceptions(int id) =>
        Execute("delete from EventException where event_id=$0", id);

    public int SaveUnit(AcademicUnitDto x)
    {
        if (x.Id == 0)
            return checked((int)Scalar("insert into AcademicUnit(study_year,name,sub_number,full_name) values($0,$1,$2,$3) returning id",
                x.StudyYear, x.Name, x.SubNumber, x.FullName));
        Execute("update AcademicUnit set study_year=$0,name=$1,sub_number=$2,full_name=$3 where id=$4",
            x.StudyYear, x.Name, x.SubNumber, x.FullName, x.Id);
        return x.Id;
    }

    public long FindReference(EditorEntity entity, string name) =>
        Scalar($"select id from {Table(entity)} where {NameColumn(entity)}=$0", name);

    public void SaveLesson(LessonDto x)
    {
        Execute("""
            insert into Lesson(id,timeslot_id,week_day_id,week_number,lesson_type_id,subject_id,note)
            values($0,$1,$2,$3,$4,$5,$6)
            on conflict(id) do update set timeslot_id=$1,week_day_id=$2,week_number=$3,
                lesson_type_id=$4,subject_id=$5,note=$6
            """, x.Id, x.TimeslotId, x.WeekDayId, x.WeekNumber, x.LessonTypeId, x.SubjectId, x.Note);
        Replace(EditorEntity.TEACHER, x.TeacherIds);
        Replace(EditorEntity.GROUP, x.AcademicUnitIds);
        Replace(EditorEntity.ROOM, x.ClassroomIds);

        void Replace(EditorEntity entity, IReadOnlyList<int> ids)
        {
            Execute($"delete from Lesson{Table(entity)} where lesson_id=$0", x.Id);
            foreach (int member in ids.Distinct())
                Execute($"insert into Lesson{Table(entity)}(lesson_id,{Column(entity)}) values($0,$1)", x.Id, member);
        }
    }

    public void ClearSchedule(int id) =>
        Execute("delete from ScheduleLesson where lesson_id=$0", id);

    public void AttachLesson(LessonDto lesson, LessonOwnerDto owner)
    {
        string column = owner.TeacherId.HasValue ? "teacher_id" : "academic_unit_id";
        int ownerId = owner.TeacherId ?? owner.AcademicUnitId ?? throw new InvalidDataException();
        long schedule = Scalar($"select id from Schedule where semester_id=$0 and source=$1 and schedule_type_id=$2 and {column}=$3 order by id desc limit 1",
            lesson.SemesterId, lesson.Source, lesson.ScheduleTypeId, ownerId);
        if (schedule == 0)
            schedule = Scalar($"insert into Schedule(semester_id,source,schedule_type_id,{column}) values($0,$1,$2,$3) returning id",
                lesson.SemesterId, lesson.Source, lesson.ScheduleTypeId, ownerId);
        Execute("insert into ScheduleLesson(schedule_id,lesson_id,occurrence_date) values($0,$1,$2)",
            schedule, lesson.Id, Iso(lesson.OccurrenceDate));
    }

    public void Dispose() => _db.Dispose();
}
