using ISPU_Alarm.AppCore.Interfaces.Errors;
using ISPU_Alarm.AppCore.Enums;
using Microsoft.Data.Sqlite;
using ISPU_Alarm.AppCore.Interfaces.DTO;
using ISPU_Alarm.AppCore.Interfaces.Repository;
using ISPU_Alarm.AppCore.Helpers;

namespace ISPU_Alarm.DAL.Repositories;

internal sealed class EditorRepository(string connectionString) : IEditorRepository, IDisposable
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

    private List<EditorRow> Read(string sql, params object?[] args)
    {
        using var cmd = Command(sql, args);
        using var reader = cmd.ExecuteReader();
        var rows = new List<EditorRow>();
        while (reader.Read())
        {
            var row = new EditorRow();
            for (int i = 0; i < reader.FieldCount; i++)
                if (!reader.IsDBNull(i)) row[reader.GetName(i)] = reader.GetString(i);
            rows.Add(row);
        }
        return rows;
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

    public List<EditorRow> Events() => Read("""
        select e.id,e.kind,e.title,e.description,e.enabled,t.*,a.*,l.*,s.name subject,k.name type,
            (select group_concat(u.full_name,'|') from LessonAcademicUnit x join AcademicUnit u on u.id=x.academic_unit_id where x.lesson_id=e.id) groups_list,
            (select group_concat(u.name,'|') from LessonTeacher x join Teacher u on u.id=x.teacher_id where x.lesson_id=e.id) teachers,
            (select group_concat(u.name,'|') from LessonClassroom x join Classroom u on u.id=x.classroom_id where x.lesson_id=e.id) rooms,
            h.semester_id term,h.schedule_type_id category,h.source,h.start_date,h.end_date,h.first_academic_week,
            sl.occurrence_date,sl.starts_at,sl.continuation
        from UserEvent e left join EventTiming t on t.event_id=e.id left join Alarm a on a.id=e.id
        left join Lesson l on l.id=e.id left join Subject s on s.id=l.subject_id left join LessonType k on k.id=l.lesson_type_id
        left join ScheduleLesson sl on sl.id=(select min(id) from ScheduleLesson where lesson_id=l.id)
        left join Schedule h on h.id=sl.schedule_id
        where not exists(select 1 from LessonOverride o where o.lesson_id=e.id)
        order by e.id desc
        """);

    public List<EditorRow> Profile() =>
        Read("select * from Questionnaire");

    public List<EditorRow> Semesters() =>
        Read("select * from Semester order by start_year desc,term desc");

    public List<EditorRow> Categories() =>
        Read("select * from ScheduleType order by category='постоянное' desc,id");

    public List<EditorRow> Games() =>
        Read("select name from Game where enabled=1");

    public List<EditorRow> Melodies() =>
        Read("select m.*,title Название,file_name Файл,path Путь,(select count(*) from Alarm where melody_id=m.id) uses from Melody m order by title,id");

    public List<EditorRow> Units() =>
        Read("select *,full_name Название,study_year Курс,name Группа,sub_number Подгруппа,case when sub_number is null then 'Группа' else 'Подгруппа' end Вид from AcademicUnit order by full_name");

    public List<EditorRow> Teachers() =>
        Read("select *,name Название,name ФИО from Teacher order by name");

    public List<EditorRow> Rooms() =>
        Read("select *,name Название from Classroom order by name");

    public List<EditorRow> Subjects() =>
        Read("select *,name Название from Subject order by name");

    public List<EditorRow> SleepRecords() =>
        Read("select *,sleep_date day from SleepRecord order by day desc,id desc");

    public List<EditorRow> HomeworkRecords() =>
        Read("select *,homework_date day from HomeworkRecord order by day desc,id desc");

    public List<EditorRow> GameRecords() =>
        Read("""
                select r.*,g.name Название,g.name Игра,case when a.game_record_id is null then 'Обычная игра' else 'Отключение будильника' end Назначение,
                    case outcome when 'won' then 'Победа' when 'lost' then 'Поражение' when 'aborted' then 'Прервана' else 'Не завершена' end Исход,
                    unixepoch(finished_at)-unixepoch(started_at) seconds
                from AllGameRecord r join Game g on g.id=r.game_id left join AlarmGameRecord a on a.game_record_id=r.id order by r.started_at desc
                """);

    public List<EditorRow> Downloads() =>
        Read("""
                select h.*,coalesce(target,source_url) Название,t.source_label "Вид расписания",study_year Курс,
                    case requested_role when 'teacher' then 'Преподаватель' else 'Группа' end Кто,
                    case status when 'ok' then 'Успешные' when 'partial' then 'Частичные' when 'failed' then 'Ошибочные'
                    when 'empty' then 'Пустые' when 'cancelled' then 'Отменённые' else 'В обработке' end Состояние,
                    case is_active when 1 then 'Активные' else 'Неактивные' end Активность
                from ScheduleHistory h left join ScheduleType t on t.id=h.schedule_type_id order by fetched_at desc
                """);

    public List<EditorRow> Pauses() =>
        Read("select * from EventPause where scope='event'");

    public List<EditorRow> Exceptions() =>
        Read("select * from EventException");

    public void SaveState(int action, EditorEntity entity, EditorScope mode) =>
        Execute("insert or replace into EditorState values(1,$0,$1,$2)", action, entity.Code(), mode.Code());

    public void SaveDraft(int action, EditorEntity entity, EditorScope mode, string json) =>
        Execute("""
                    insert or replace into EditorDraft(action,entity,mode,state_json) values($0,$1,$2,$3)
                    """, action, entity.Code(), mode.Code(), json);

    public List<EditorRow> Drafts() =>
        Read("select * from EditorDraft");

    public List<EditorRow> State() =>
        Read("select * from EditorState");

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
    private static string OwnerColumn(string column) => column is "teacher_id" or "academic_unit_id"
        ? column : throw new InvalidOperationException();

    public void SetMelody(int alarmId, int? melodyId) =>
        Execute("update Alarm set melody_id=$0 where id=$1", melodyId, alarmId);

    public void AddMelody(string title, string fileName, string path) =>
        Execute("insert into Melody(title,file_name,path) values($0,$1,$2)", title, fileName, path);

    public void ChangeMelody(string title, string fileName, string path, int id) =>
        Execute("update Melody set title=$0,file_name=$1,path=$2 where id=$3", title, fileName, path, id);

    public void AddName(EditorEntity entity, string name) =>
        Execute($"insert into {Table(entity)}(name) values($0)", name);

    public void ChangeName(EditorEntity entity, string name, int id) =>
        Execute($"update {Table(entity)} set name=$0 where id=$1", name, id);

    public void ClearDraft(int action, EditorEntity entity) =>
        Execute("delete from EditorDraft where action=$0 and entity=$1", action, entity.Code());

    public List<EditorRow> Replacements(int id) =>
        Read("select replacement_event_id id from EventException where event_id=$0 and action='replace'", id);

    public void DeleteEvent(long id) =>
        Execute("delete from UserEvent where id=$0", id);

    public void DeleteRecord(EditorEntity entity, int id) =>
        Execute($"delete from {Table(entity)} where id=$0", id);

    public void AddDiary(EditorEntity entity, string day, string? start, string? end, int duration) =>
        Execute($"insert into {Table(entity)}({Column(entity)},started_at,finished_at,duration_minutes) values($0,$1,$2,$3)", day, start, end, duration);

    public void ChangeDiary(EditorEntity entity, string day, string? start, string? end, int duration, int id) =>
        Execute($"update {Table(entity)} set {Column(entity)}=$0,started_at=$1,finished_at=$2,duration_minutes=$3,updated_at=current_timestamp where id=$4", day, start, end, duration, id);

    public void AddEvent(string kind, string title, string description, bool enabled) =>
        Execute("insert into UserEvent(kind,title,description,enabled) values($0,$1,$2,$3)", kind, title, description, enabled);

    public long LastId() =>
        Scalar("select last_insert_rowid()");

    public void ResetAnchor(int id) =>
        Execute("update Alarm set mode='standalone',lost_anchor=0 where id=$0", id);

    public void ChangeEvent(string title, string description, bool enabled, int id) =>
        Execute("update UserEvent set title=$0,description=$1,enabled=$2,updated_at=current_timestamp where id=$3", title, description, enabled, id);

    public void DeleteTiming(int id) =>
        Execute("delete from EventTiming where event_id=$0", id);

    public void SaveAlarm(int id, AlarmMode mode, int? semester, bool profile, int? days, string? fromDate,
        string? throughDate, int? anchor, int offset, bool game, bool sound, int? melody,
        bool vibration, bool repeat, int? interval, int? count, int? snooze, bool flashlight) =>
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
            """, id, mode.Code(), semester, profile, days, fromDate, throughDate, anchor, offset, game, sound, melody, vibration, repeat, interval, count, snooze, flashlight);

    public void AddTiming(int id, string start, string? end) =>
        Execute("insert into EventTiming(event_id,one_time_start,one_time_end) values($0,$1,$2)", id, start, end);

    public void AddRecurring(int id, string frequency, int interval, string start, string? until, int? days, int time,
        int? end, int? nextDay) =>
        Execute("""
            insert into EventTiming(event_id,is_recurring,rec_frequency,rec_interval,rec_start_date,rec_until_date,days_of_week,rec_start_time,rec_end_time,end_day_offset)
            values($0,1,$1,$2,$3,$4,$5,$6,$7,$8)
            """, id, frequency, interval, start, until, days, time, end, nextDay);

    public void AddPause(string scope, int? id, string start, string end) =>
        Execute("""
            insert into EventPause(scope,event_id,from_date,through_date)
            select $0,$1,$2,$3 where not exists(select 1 from EventPause where scope=$0 and event_id is $1 and from_date=$2 and through_date=$3)
            """, scope, id, start, end);

    public long Replacement(int id, string start) =>
        Scalar("select replacement_event_id from EventException where event_id=$0 and original_start=$1", id, start);

    public void SetException(int id, string start, string action, int? replacement) =>
        Execute("insert or replace into EventException values($0,$1,$2,$3)", id, start, action, replacement);

    public void DeletePauses(int id) =>
        Execute("delete from EventPause where event_id=$0", id);

    public void ClearExceptions(int id) =>
        Execute("delete from EventException where event_id=$0", id);

    public void AddUnit(string year, string name, string? sub, string full) =>
        Execute("insert into AcademicUnit(study_year,name,sub_number,full_name) values($0,$1,$2,$3)", year, name, sub, full);

    public void ChangeUnit(string year, string name, string? sub, string full, int id) =>
        Execute("update AcademicUnit set study_year=$0,name=$1,sub_number=$2,full_name=$3 where id=$4", year, name, sub, full, id);

    public long FindReference(EditorEntity entity, string name) =>
        Scalar($"select id from {Table(entity)} where {NameColumn(entity)}=$0", name);

    public void SaveLesson(int id, int pair, int day, int week, string kind, int? subject, string note) =>
        Execute("""
            insert into Lesson(id,timeslot_id,week_day_id,week_number,lesson_type_id,subject_id,note)
            values($0,$1,$2,$3,(select id from LessonType where name=$4),$5,$6)
            on conflict(id) do update set timeslot_id=excluded.timeslot_id,week_day_id=excluded.week_day_id,
                week_number=excluded.week_number,lesson_type_id=excluded.lesson_type_id,subject_id=excluded.subject_id,note=excluded.note
            """, id, pair, day, week, kind, subject, note);

    public void ClearSchedule(int id) =>
        Execute("delete from ScheduleLesson where lesson_id=$0", id);

    public void ClearMembers(EditorEntity entity, int id) =>
        Execute($"delete from Lesson{Table(entity)} where lesson_id=$0", id);

    public void AddMember(EditorEntity entity, int id, int member) =>
        Execute($"insert into Lesson{Table(entity)}(lesson_id,{Column(entity)}) values($0,$1)", id, member);

    public List<EditorRow> Owners(int id) =>
        Read("select * from LessonOwner where lesson_id=$0", id);

    public long FindSchedule(string entity, int term, string source, int category, string owner) =>
        Scalar($"select id from Schedule where semester_id=$0 and source=$1 and schedule_type_id=$2 and {OwnerColumn(entity)}=$3 order by id desc limit 1", term, source, category, owner);

    public void AddSchedule(string entity, int term, string source, int category, string owner) =>
        Execute($"insert into Schedule(semester_id,source,schedule_type_id,{OwnerColumn(entity)}) values($0,$1,$2,$3)", term, source, category, owner);

    public void AddScheduleLesson(long schedule, int id, string? date) =>
        Execute("insert into ScheduleLesson(schedule_id,lesson_id,occurrence_date) values($0,$1,$2)", schedule, id, date);

    public void Dispose() => _db.Dispose();
}
