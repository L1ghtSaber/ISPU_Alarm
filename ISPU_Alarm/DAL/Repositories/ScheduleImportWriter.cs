using ISPU_Alarm.AppCore.Interfaces.Errors;
using System.Globalization;
using System.Text.Json;
using ISPU_Alarm.AppCore.Interfaces.DTO;
using ISPU_Alarm.AppCore.Helpers;
using ISPU_Alarm.AppCore.Interfaces.Repository;
using ISPU_Alarm.DAL.ApiClients;
using Microsoft.Data.Sqlite;

namespace ISPU_Alarm.DAL.Repositories;

internal sealed class ScheduleImportWriter(SqliteConnection db, SqliteTransaction transaction, CancellationToken token)
{
    private readonly HashSet<(long Semester, long Type, long? Unit, long? Teacher)> _written = [];

    private SqliteCommand Command(string text, params object?[] args)
    {
        token.ThrowIfCancellationRequested();
        var command = db.CreateCommand();
        command.Transaction = transaction;
        command.CommandText = text;
        for (int i = 0; i < args.Length; i++)
            command.Parameters.AddWithValue("$p" + i, args[i] ?? DBNull.Value);
        return command;
    }

    private long Sql(string text, params object?[] args)
    {
        using var command = Command(text, args);
        return command.ExecuteScalar() is long value ? value : 0;
    }

    private long? OwnerId(string sql, long schedule)
    {
        long id = Sql(sql, schedule);
        return id == 0 ? null : id;
    }

    private static string? Iso(DateOnly? date) => date?.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture);

    internal void WritePage(ScheduleImportDto import, ImportPageDto page, ShouldDisableObsoleteLesson disableObsolete)
    {
        long semester = Sql("""
            insert into Semester(start_year,term) values($p0,$p1)
            on conflict(start_year,term) do update set term=excluded.term returning id
            """, page.StartYear, page.Term);
        long type = Sql("""
            insert into ScheduleType(category,source_label) values($p0,$p0)
            on conflict(source_label) do update set source_label=excluded.source_label returning id
            """, import.ScheduleType);
        var owner = page.Owner;
        long? teacher = import.IsTeacher ? Teacher(owner.Name, owner.ExternalId) : null;
        long? unit = import.IsTeacher ? null : Unit(owner.Name, owner.ExternalId, owner.Subgroup);
        var period = page.Period;
        long schedule = Sql("""
            insert into Schedule(semester_id,source,schedule_type_id,academic_unit_id,teacher_id,
              start_date,end_date,first_academic_week,source_header)
            values($p0,$p1,$p2,$p3,$p4,$p5,$p6,$p7,$p8)
            on conflict do update set source_header=excluded.source_header,
              first_academic_week=excluded.first_academic_week returning id
            """, semester, ScheduleSite.Url, type, unit, teacher, Iso(period?.Start), Iso(period?.End),
            period?.FirstAcademicWeek, period?.Header);
        if (!_written.Add((semester, type, unit, teacher))) throw new AppErrorException(AppErrorCode.DUPLICATE_IMPORT_PAGE);
        long batch = Sql("""
            insert into RAW_ScheduleImport(source_url,semester_id,schedule_type_id,requested_role,target,study_year,
              status,parser_version,accepted_partial)
            values($p0,$p1,$p2,$p3,$p4,(select study_year from AcademicUnit where id=$p7),$p5,'4',$p6) returning id
            """, ScheduleSite.Url, semester, type, import.IsTeacher ? "teacher" : "student",
            owner.Name, import.AcceptedPartial ? "partial" : "ok", import.AcceptedPartial, unit);

        BeginReplacement(schedule);
        long pageId = Sql("""
            insert into SchedulePageSource(import_id,schedule_id,page_key,selection_json,status,is_active)
            select $p0,$p1,'main',json_object('id',$p2,'faculty',$p3,'subgroup',$p4,
              'start',s.start_date,'end',s.end_date,'header',s.source_header,'week',s.first_academic_week),$p5,1 from Schedule s where s.id=$p1 returning id
            """, batch, schedule, owner.ExternalId, owner.Faculty, owner.Subgroup,
            import.AcceptedPartial ? "partial" : "ok");
        Activate(pageId, schedule);
        foreach (var slot in page.Slots)
        {
            for (int part = 0; part < slot.Lessons.Count; part++)
                WriteLesson(batch, pageId, unit, teacher, slot, part);
        }
        Retire(disableObsolete);
    }

    private void BeginReplacement(long schedule)
    {
        // период мог измениться, область замены определяется владельцем и видом
        Sql("drop table if exists temp.PreviousLesson");
        Sql("""
            create temp table PreviousLesson as
            select sl.id, sl.lesson_id, sl.raw_lesson_id, l.week_number, l.week_day_id,
                   l.timeslot_id, sl.occurrence_date, sl.part, l.source_text
            from Schedule s join Schedule target on target.id=$p0
            join ScheduleLesson sl on sl.schedule_id=s.id join Lesson l on l.id=sl.lesson_id
            where s.semester_id=target.semester_id and s.source=target.source
              and s.schedule_type_id=target.schedule_type_id
              and s.academic_unit_id is target.academic_unit_id and s.teacher_id is target.teacher_id
            """, schedule);
        Sql("create index temp.ix_previous_raw on PreviousLesson(raw_lesson_id)");
        Sql("create index temp.ix_previous_slot on PreviousLesson(week_number,week_day_id,timeslot_id,part)");
        Sql("""
            delete from ScheduleLesson where id in (select id from PreviousLesson)
            """);
        Sql("""
            update SchedulePageSource set is_active=0 where is_active=1 and schedule_id in (
                select s.id from Schedule s join Schedule target on target.id=$p0
                where s.semester_id=target.semester_id and s.source=target.source
                  and s.schedule_type_id=target.schedule_type_id
                  and s.academic_unit_id is target.academic_unit_id and s.teacher_id is target.teacher_id)
            """, schedule);
    }

    private void Activate(long page, long schedule)
    {
        Sql("update SchedulePageSource set is_active=1 where id=$p0", page);
        Sql("""
            update Schedule set selection_json=(select selection_json from SchedulePageSource where id=$p0)
            where id=$p1
            """, page, schedule);
    }

    private long Previous(int week, int day, int number, int part, string? date, string text, long? raw = null)
    {
        // общая запись остаётся в других расписаниях без изменений
        return Sql("""
            select p.lesson_id from PreviousLesson p
            where (p.raw_lesson_id=$p6 or (p.week_number=$p0 and p.week_day_id=$p1 and p.timeslot_id=$p2
                   and p.part=$p3 and p.occurrence_date is $p4 and p.source_text=$p5))
              and not exists(select 1 from ScheduleLesson x where x.lesson_id=p.lesson_id)
            order by (p.raw_lesson_id=$p6) desc, p.id limit 1
            """, week, day, number, part, date, text, raw);
    }

    private void Attach(long raw, long id)
    {
        Sql("""
            insert into ScheduleLesson(schedule_id,lesson_id,raw_lesson_id,occurrence_date,
                starts_at,ends_at,row_span,continuation,part)
            select p.schedule_id,$p1,r.id,r.lesson_date,r.starts_at,r.ends_at,r.row_span,
                   coalesce(json_extract(r.parsed_json,'$.continuation'),0),r.part
            from RAW_Lesson r join SchedulePageSource p on p.id=r.page_id where r.id=$p0
            """, raw, id);
    }

    private void WriteLesson(long batch, long page, long? unit, long? teacher, ScheduleSlotDto slot, int part)
    {
        var item = slot.Lessons[part];
        string? date = Iso(slot.Date);
        long id = Previous(slot.Week, slot.Day, slot.Number, part, date, item.SourceText);
        id = Apply(id, unit, teacher, slot.Week, slot.Day, slot.Number, item);
        long raw = Sql("""
            insert into RAW_Lesson(import_id,page_id,week_number,week_day_id,slot_number,lesson_date,
              starts_at,ends_at,row_span,part,raw_text,parsed_json,parse_status)
            values($p0,$p1,$p2,$p3,$p4,$p5,$p6,$p7,$p8,$p9,$p10,
              json_object('continuation',$p11,'kind',$p12,'original',json($p13)),$p14) returning id
            """, batch, page, slot.Week, slot.Day, slot.Number, date,
            slot.EndTime == default ? null : (int)slot.StartTime.TotalMinutes,
            slot.EndTime == default ? null : (int)slot.EndTime.TotalMinutes,
            slot.RowSpan, part, slot.Text, slot.IsContinuation, item.Kind,
            JsonSerializer.Serialize(item, ImportJson.Default.ScheduleLessonDto), item.IsRecognized ? "ok" : "partial");
        Attach(raw, id);
    }

    private long Apply(long id, long? unit, long? teacher, int week, int day, int number, ScheduleLessonDto item)
    {
        string title = item.IsRecognized ? item.Subject : item.SourceText;
        long? subject = string.IsNullOrWhiteSpace(item.Subject) ? null : Sql("""
            insert into Subject(name) values($p0) on conflict(name) do update set name=excluded.name returning id
            """, item.Subject);
        long? type = string.IsNullOrWhiteSpace(item.Kind) && !item.IsRecognized ? null : LessonType(item.Kind);
        if (id == 0)
            id = Sql("insert into UserEvent(title) values($p0) returning id", title);
        else
            Sql("update UserEvent set title=$p0,updated_at=current_timestamp where id=$p1 and kind='lesson'", title, id);

        Sql("""
            insert into Lesson(id,week_number,week_day_id,timeslot_id,subject_id,lesson_type_id,note,source_text,is_partial)
            values($p0,$p1,$p2,$p3,$p4,$p5,$p6,$p7,$p8)
            on conflict(id) do update set week_number=$p1,week_day_id=$p2,timeslot_id=$p3,
              subject_id=$p4,lesson_type_id=$p5,note=$p6,source_text=$p7,is_partial=$p8
            """, id, week, day, number, subject, type, item.Note, item.SourceText, !item.IsRecognized);

        Sql("delete from LessonAcademicUnit where lesson_id=$p0", id);
        Sql("delete from LessonTeacher where lesson_id=$p0", id);
        Sql("delete from LessonClassroom where lesson_id=$p0", id);
        foreach (var name in item.Groups.Distinct())
            Sql("insert or ignore into LessonAcademicUnit(lesson_id,academic_unit_id) values($p0,$p1)", id, unit ?? Unit(name));
        foreach (var name in item.Teachers.Distinct())
            Sql("insert or ignore into LessonTeacher(lesson_id,teacher_id) values($p0,$p1)", id, teacher ?? Teacher(name));
        foreach (var room in item.Room.Split(',', StringSplitOptions.TrimEntries | StringSplitOptions.RemoveEmptyEntries))
        {
            long roomId = Sql("""
                insert into Classroom(name) values($p0) on conflict(name) do update set name=excluded.name returning id
                """, room);
            Sql("insert or ignore into LessonClassroom(lesson_id,classroom_id) values($p0,$p1)", id, roomId);
        }
        return id;
    }

    internal void Restore(int semester, int batch, ShouldDisableObsoleteLesson disable)
    {
        var pages = new List<long>();
        using (var cmd = Command("""
            select p.id from SchedulePageSource p join RAW_ScheduleImport i on i.id=p.import_id
            where i.id=$p0 and i.semester_id=$p1 and (i.status='ok' or i.accepted_partial=1)
              and p.status in ('ok','partial')
            """, batch, semester))
        using (var rows = cmd.ExecuteReader())
            while (rows.Read()) pages.Add(rows.GetInt64(0));
        if (pages.Count == 0) throw new AppErrorException(AppErrorCode.IMPORT_UNAVAILABLE);
        foreach (long page in pages)
        {
            long schedule = Sql("select schedule_id from SchedulePageSource where id=$p0", page);
            if (schedule == 0) schedule = RestoreOwner(page);
            long? unit = OwnerId("select academic_unit_id from Schedule where id=$p0", schedule);
            long? teacher = OwnerId("select teacher_id from Schedule where id=$p0", schedule);
            BeginReplacement(schedule);
            Activate(page, schedule);
            Sql("""
                update Schedule set source_header=json_extract(selection_json,'$.header'),
                    first_academic_week=json_extract(selection_json,'$.week') where id=$p0
                """, schedule);
            var changes = new List<Action>();
            using (var cmd = Command("""
                select id,week_number,week_day_id,slot_number,lesson_date,part,json_extract(parsed_json,'$.original')
                from RAW_Lesson where page_id=$p0 and parse_status <> 'failed' order by id
                """, page))
            using (var rows = cmd.ExecuteReader())
            {
                while (rows.Read())
                {
                    token.ThrowIfCancellationRequested();
                    long raw = rows.GetInt64(0);
                    int week = rows.GetInt32(1), day = rows.GetInt32(2), number = rows.GetInt32(3);
                    string? date = rows.IsDBNull(4) ? null : rows.GetString(4);
                    int part = rows.GetInt32(5);
                    var item = JsonSerializer.Deserialize(rows.GetString(6), ImportJson.Default.ScheduleLessonDto)
                        ?? throw new AppErrorException(AppErrorCode.SOURCE_DATA_MISSING);
                    changes.Add(() =>
                    {
                        long old = Previous(week, day, number, part, date, item.SourceText, raw);
                        long id = Apply(old, unit, teacher, week, day, number, item);
                        Sql("update UserEvent set enabled=1 where id=$p0", id);
                        Attach(raw, id);
                    });
                }
            }
            if (changes.Count == 0) throw new AppErrorException(AppErrorCode.IMPORT_HAS_NO_LESSONS);
            foreach (var change in changes) change();
            Retire(disable);
        }
    }

    private long RestoreOwner(long page)
    {
        string name, external;
        string? subgroup;
        bool isTeacher;
        using (var cmd = Command("""
            select i.target,i.requested_role,json_extract(p.selection_json,'$.id'),
                   json_extract(p.selection_json,'$.subgroup')
            from SchedulePageSource p join RAW_ScheduleImport i on i.id=p.import_id where p.id=$p0
            """, page))
        using (var row = cmd.ExecuteReader())
        {
            if (!row.Read()) throw new AppErrorException(AppErrorCode.PAGE_UNAVAILABLE);
            name = row.GetString(0);
            isTeacher = row.GetString(1) == "teacher";
            external = row.IsDBNull(2) ? "" : row.GetString(2);
            subgroup = row.IsDBNull(3) ? null : row.GetString(3);
        }
        long? teacher = isTeacher ? Teacher(name, external) : null;
        long? unit = isTeacher ? null : Unit(name, external, subgroup);
        long schedule = Sql("""
            insert into Schedule(semester_id,source,schedule_type_id,academic_unit_id,teacher_id,start_date,end_date)
            select i.semester_id,i.source_url,i.schedule_type_id,$p1,$p2,
                   json_extract(p.selection_json,'$.start'),json_extract(p.selection_json,'$.end')
            from SchedulePageSource p join RAW_ScheduleImport i on i.id=p.import_id where p.id=$p0
            on conflict do update set source=excluded.source returning id
            """, page, unit, teacher);
        Sql("update SchedulePageSource set schedule_id=$p1 where id=$p0", page, schedule);
        return schedule;
    }

    private void Retire(ShouldDisableObsoleteLesson disable)
    {
        var ids = new List<long>();
        using (var cmd = Command("""
            select distinct p.lesson_id, exists(select 1 from Alarm a where a.anchor_event_id=p.lesson_id)
            from PreviousLesson p where not exists(select 1 from ScheduleLesson sl where sl.lesson_id=p.lesson_id)
            """))
        using (var rows = cmd.ExecuteReader())
            while (rows.Read())
                if (disable(rows.GetBoolean(1))) ids.Add(rows.GetInt64(0));
        foreach (long id in ids)
            Sql("update UserEvent set enabled=0,updated_at=current_timestamp where id=$p0", id);
        Sql("drop table temp.PreviousLesson");
    }

    private long LessonType(string kind)
    {
        string name = kind.Split(',')[0].Trim() switch
        {
            "lecture" => "лек.", "seminar" => "сем.", "lab" => "лаб.",
            "к.проект" or "к.проект." or "к.пр" => "к.пр.", "к.раб" => "к.раб.",
            var value => value
        };
        long id = Sql("select id from LessonType where name=$p0", name);
        if (id != 0) return id;
        long free = Enumerable.Range(1, 32).FirstOrDefault(i =>
            Sql("select count(*) from LessonType where id=$p0", i) == 0);
        if (free != 0 && name.Length != 0)
            return Sql("insert into LessonType(id,name) values($p0,$p1) returning id", free, name);
        return Sql("select id from LessonType where name='др.'");
    }

    private long Teacher(string name, string? external = null)
    {
        long id = Sql("""
            select t.id from Teacher t where t.name=$p0 and ($p1 is null or not exists(
              select 1 from Schedule s
              where s.teacher_id=t.id and json_extract(s.selection_json,'$.id')<>$p1))
            order by t.id limit 1
            """, name, external);
        return id != 0 ? id : Sql("insert into Teacher(name) values($p0) returning id", name);
    }

    private long Unit(string fullName, string? external = null, string? subgroup = null)
    {
        string name = fullName;
        int year = name[0] - '0';
        string group = name[2..];
        try { (_, group, subgroup) = QuestionnaireTargetNormalizer.ParseSubgroup(name); }
        catch (AppInputException)
        {
            if (string.IsNullOrWhiteSpace(subgroup)) subgroup = null;
            else if (group.EndsWith(subgroup, StringComparison.OrdinalIgnoreCase) && group.Length > subgroup.Length)
                group = group[..^subgroup.Length];
        }
        for (int suffix = 1; ; suffix++)
        {
            long id = Sql("select id from AcademicUnit where full_name=$p0", name);
            if (id == 0)
                return Sql("insert into AcademicUnit(study_year,name,sub_number,full_name) values($p0,$p1,$p2,$p3) returning id",
                    year, group, subgroup, name);
            if (external == null || Sql("""
                select 1 from Schedule s
                where s.academic_unit_id=$p0 and json_extract(s.selection_json,'$.id')<>$p1 limit 1
                """, id, external) == 0) return id;
            name = $"{fullName} ({suffix + 1})";
        }
    }
}

[System.Text.Json.Serialization.JsonSerializable(typeof(ScheduleLessonDto))]
internal partial class ImportJson : System.Text.Json.Serialization.JsonSerializerContext { }
