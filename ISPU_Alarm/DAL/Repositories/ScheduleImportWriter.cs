using System.Globalization;
using System.Text.Json;
using ISPU_Alarm.AppCore.Interfaces.DTO;
using ISPU_Alarm.AppCore.Interfaces.Repository;
using ISPU_Alarm.AppCore.Helpers;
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
        return Convert.ToInt64(command.ExecuteScalar());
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
        if (!_written.Add((semester, type, unit, teacher))) throw new InvalidDataException("Повтор одной страницы в загрузке.");
        long batch = Sql("""
            insert into RAW_ScheduleImport(source_url,semester_id,schedule_type_id,requested_role,target,
              status,parser_version,accepted_partial)
            values($p0,$p1,$p2,$p3,$p4,$p5,'4',$p6) returning id
            """, ScheduleSite.Url, semester, type, import.IsTeacher ? "teacher" : "student",
            owner.Name, import.AcceptedPartial ? "partial" : "ok", import.AcceptedPartial);

        var previousPages = new List<long>();
        using (var find = Command("""
            select p.id from SchedulePageSource p join Schedule s on s.id=p.schedule_id
            where p.is_active=1 and p.page_key='main' and s.semester_id=$p0 and s.source=$p1
              and s.schedule_type_id=$p2 and s.academic_unit_id is $p3 and s.teacher_id is $p4
            order by p.import_id desc
            """, semester, ScheduleSite.Url, type, unit, teacher))
        using (var rows = find.ExecuteReader())
            while (rows.Read()) previousPages.Add(rows.GetInt64(0));
        long previous = previousPages.FirstOrDefault();
        foreach (long old in previousPages)
            Sql("update SchedulePageSource set is_active=0 where id=$p0", old);
        long pageId = Sql("""
            insert into SchedulePageSource(import_id,schedule_id,page_key,selection_json,status,is_active)
            values($p0,$p1,'main',json_object('id',$p2,'faculty',$p3,'subgroup',$p4),$p5,1) returning id
            """, batch, schedule, owner.ExternalId, owner.Faculty, owner.Subgroup,
            import.AcceptedPartial ? "partial" : "ok");
        foreach (var slot in page.Slots)
        {
            for (int part = 0; part < slot.Lessons.Count; part++)
                WriteLesson(batch, pageId, previous, unit, teacher, slot, part);
        }
        foreach (long old in previousPages)
        {
            Retire(old, disableObsolete);
            RemoveReplacedPage(old);
        }
    }

    private void RemoveReplacedPage(long page)
    {
        long schedule = Sql("select schedule_id from SchedulePageSource where id=$p0", page);
        long batch = Sql("select import_id from SchedulePageSource where id=$p0", page);
        // сохраняем происхождение исчезнувших пар с действующими привязками
        if (Sql("""
            select 1 from RAW_Lesson r join ScheduleLesson sl on sl.raw_lesson_id=r.id
            join Alarm a on a.anchor_event_id=sl.lesson_id where r.page_id=$p0
            and not exists(select 1 from ActiveScheduleLesson v where v.lesson_id=sl.lesson_id) limit 1
            """, page) != 0) return;
        Sql("delete from ScheduleLesson where raw_lesson_id in (select id from RAW_Lesson where page_id=$p0)", page);
        Sql("delete from RAW_Lesson where page_id=$p0", page);
        Sql("delete from SchedulePageSource where id=$p0", page);
        Sql("delete from Schedule where id=$p0 and not exists(select 1 from SchedulePageSource where schedule_id=$p0)", schedule);
        Sql("""
            delete from RAW_ScheduleImport where id=$p0
              and not exists(select 1 from SchedulePageSource where import_id=$p0)
              and not exists(select 1 from RAW_Lesson where import_id=$p0)
            """, batch);
    }

    private void WriteLesson(long batch, long page, long previous, long? unit, long? teacher,
        ScheduleSlotDto slot, int part)
    {
        var item = slot.Lessons[part];
        string? date = Iso(slot.Date);
        long id = previous == 0 ? 0 : Sql("""
            select sl.lesson_id from RAW_Lesson r join ScheduleLesson sl on sl.raw_lesson_id=r.id
            where r.page_id=$p0 and r.week_number=$p1 and r.week_day_id=$p2 and r.slot_number=$p3
              and r.part=$p4 and r.lesson_date is $p5
            """, previous, slot.Week, slot.Day, slot.Number, part, date);
        // не переносим будильник или скрытие на другой предмет в той же позиции
        if (id != 0 && Sql("""
            select 1 from UserEvent e join Lesson l on l.id=e.id
            where e.id=$p0 and (e.enabled=0 or exists(select 1 from Alarm where anchor_event_id=e.id))
              and coalesce(l.source_text,'')<>$p1
            """, id, item.SourceText) != 0) id = 0;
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
        Sql("insert into ScheduleLesson(raw_lesson_id,lesson_id,occurrence_date) values($p0,$p1,$p2)", raw, id, date);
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

    internal void Restore(int semester, int batch)
    {
        using var cmd = Command("""
            select r.id, sl.lesson_id, s.academic_unit_id, s.teacher_id, r.week_number, r.week_day_id,
                   r.slot_number, r.lesson_date, json_extract(r.parsed_json,'$.original'),
                   r.raw_text, i.target, json_extract(r.parsed_json,'$.kind'), r.part, i.parser_version
            from RAW_ScheduleImport i join SchedulePageSource p on p.import_id=i.id
            join Schedule s on s.id=p.schedule_id join RAW_Lesson r on r.page_id=p.id
            left join ScheduleLesson sl on sl.raw_lesson_id=r.id
            where i.id=$p0 and s.semester_id=$p1 and p.is_active=1
              and (i.status='ok' or i.accepted_partial=1)
            """, batch, semester);
        var changes = new List<Action>();
        using (var rows = cmd.ExecuteReader())
        {
            long? Id(int i) => rows.IsDBNull(i) ? null : rows.GetInt64(i);
            while (rows.Read())
            {
                token.ThrowIfCancellationRequested();
                long raw = rows.GetInt64(0), old = Id(1) ?? 0;
                long? unit = Id(2), teacher = Id(3);
                int week = rows.GetInt32(4), day = rows.GetInt32(5), number = rows.GetInt32(6);
                string? date = rows.IsDBNull(7) ? null : rows.GetString(7);
                ScheduleLessonDto? item = null;
                if (!rows.IsDBNull(8))
                    item = JsonSerializer.Deserialize(rows.GetString(8), ImportJson.Default.ScheduleLessonDto);
                else if (rows.GetString(13) == "3")
                {
                    var parts = LessonParser.ParseSlot(rows.GetString(9), teacher.HasValue,
                        rows.GetString(10), rows.IsDBNull(11) ? "" : rows.GetString(11));
                    item = parts.Where(x => x.IsRecognized).ElementAtOrDefault(rows.GetInt32(12));
                }
                if (item == null) throw new InvalidDataException("Недостаточно исходных данных для восстановления. Изменения отменены.");
                changes.Add(() =>
                {
                    long id = Apply(old, unit, teacher, week, day, number, item);
                    Sql("update UserEvent set enabled=1 where id=$p0 and kind='lesson'", id);
                    if (old == 0)
                        Sql("insert into ScheduleLesson(raw_lesson_id,lesson_id,occurrence_date) values($p0,$p1,$p2)", raw, id, date);
                    else
                        Sql("update ScheduleLesson set occurrence_date=$p2 where raw_lesson_id=$p0 and lesson_id=$p1", raw, id, date);
                });
            }
        }
        if (changes.Count == 0) throw new InvalidOperationException("Данные истории изменились. Повторите выбор.");
        foreach (var change in changes) change();
    }

    private void Retire(long previous, ShouldDisableObsoleteLesson disable)
    {
        using var cmd = Command("""
            select e.id, exists(select 1 from Alarm a where a.anchor_event_id=e.id)
            from UserEvent e where e.kind='lesson' and e.id in (
                select sl.lesson_id from ScheduleLesson sl join RAW_Lesson r on r.id=sl.raw_lesson_id
                where r.page_id=$p0)
            and not exists(select 1 from ActiveScheduleLesson a where a.lesson_id=e.id)
            """, previous);
        var ids = new List<long>();
        using (var rows = cmd.ExecuteReader())
            while (rows.Read())
                if (disable(rows.GetBoolean(1))) ids.Add(rows.GetInt64(0));
        foreach (long id in ids)
            Sql("update UserEvent set enabled=0,updated_at=current_timestamp where id=$p0", id);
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
        long free = Enumerable.Range(1, 16).FirstOrDefault(i =>
            Sql("select count(*) from LessonType where id=$p0", i) == 0);
        if (free != 0 && name.Length != 0)
            return Sql("insert into LessonType(id,name) values($p0,$p1) returning id", free, name);
        return Sql("select id from LessonType where name='др.'");
    }

    private long Teacher(string name, string? external = null)
    {
        long id = Sql("""
            select t.id from Teacher t where t.name=$p0 and ($p1 is null or not exists(
              select 1 from Schedule s join SchedulePageSource p on p.schedule_id=s.id
              where s.teacher_id=t.id and json_extract(p.selection_json,'$.id')<>$p1))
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
        catch (ArgumentException)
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
                select 1 from Schedule s join SchedulePageSource p on p.schedule_id=s.id
                where s.academic_unit_id=$p0 and json_extract(p.selection_json,'$.id')<>$p1 limit 1
                """, id, external) == 0) return id;
            name = $"{fullName} ({suffix + 1})";
        }
    }
}

[System.Text.Json.Serialization.JsonSerializable(typeof(ScheduleLessonDto))]
internal partial class ImportJson : System.Text.Json.Serialization.JsonSerializerContext { }
