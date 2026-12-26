using System.Globalization;
using ISPU_Alarm.AppCore.Helpers;
using ISPU_Alarm.AppCore.Interfaces.DTO;
using Microsoft.Data.Sqlite;

namespace ISPU_Alarm.DAL.Repositories;

internal static class ScheduleImportReader
{
    internal static List<ScheduleDownloadDto> Read(SqliteConnection db, int semesterId)
    {
        using var cmd = db.CreateCommand();
        cmd.Parameters.AddWithValue("$semester", semesterId);
        cmd.CommandText = """
            select s.id, t.source_label, case when s.teacher_id is null then 'student' else 'teacher' end,
                   coalesce(owner.full_name, lecturer.name), max(l.is_partial) over (partition by s.id),
                   json_extract(identity_source.selection_json,'$.id'), json_extract(identity_source.selection_json,'$.faculty'),
                   coalesce(json_extract(identity_source.selection_json,'$.subgroup'),owner.sub_number),
                   s.source_header, s.start_date, s.end_date, s.first_academic_week,
                   l.week_number, l.week_day_id, l.timeslot_id, sl.occurrence_date,
                   coalesce(sl.starts_at,cast(substr(ts.start_time,1,2) as integer)*60+cast(substr(ts.start_time,4,2) as integer)),
                   coalesce(sl.ends_at,cast(substr(ts.end_time,1,2) as integer)*60+cast(substr(ts.end_time,4,2) as integer)),
                   sl.row_span, sl.continuation, coalesce(l.source_text,e.title),
                   coalesce(sh.name,sub.name,'???'), coalesce(lt.name,''), coalesce(l.note,''),
                   (select group_concat(coalesce(h.name,a.full_name),char(31)) from LessonAcademicUnit la
                    join AcademicUnit a on a.id=la.academic_unit_id
                    left join AcademicUnitHistory h on h.academic_unit_id=a.id and h.semester_id=s.semester_id
                    where la.lesson_id=l.id),
                   (select group_concat(coalesce(h.name,te.name),char(31)) from LessonTeacher x
                    join Teacher te on te.id=x.teacher_id
                    left join TeacherHistory h on h.teacher_id=te.id and h.semester_id=s.semester_id
                    where x.lesson_id=l.id),
                   (select group_concat(coalesce(h.name,c.name),', ') from LessonClassroom lc
                    join Classroom c on c.id=lc.classroom_id
                    left join ClassroomHistory h on h.classroom_id=c.id and h.semester_id=s.semester_id
                    where lc.lesson_id=l.id), l.is_partial, coalesce(l.source_text,e.title), l.id
            from ActiveScheduleLesson v
            join Schedule s on s.id=v.schedule_id
            join Schedule identity_source on identity_source.id=coalesce((
                select x.id from Schedule x
                where x.semester_id=s.semester_id and x.source=s.source
                  and x.academic_unit_id is s.academic_unit_id and x.teacher_id is s.teacher_id
                  and json_extract(x.selection_json,'$.id') is not null
                order by x.id desc limit 1),s.id)
            join ScheduleLesson sl on sl.id=v.link_id
            join ScheduleType t on t.id=s.schedule_type_id
            left join AcademicUnit owner on owner.id=s.academic_unit_id
            left join Teacher lecturer on lecturer.id=s.teacher_id
            left join LessonOverride change on change.lesson_id=sl.lesson_id
            join Lesson l on l.id=coalesce(change.replacement_event_id,sl.lesson_id)
            join UserEvent e on e.id=l.id
            join Timeslot ts on ts.id=l.timeslot_id
            left join Subject sub on sub.id=l.subject_id
            left join LessonType lt on lt.id=l.lesson_type_id
            left join SubjectHistory sh on sh.subject_id=sub.id and sh.semester_id=s.semester_id
            where coalesce(change.hidden,0)=0 and s.semester_id=$semester and e.enabled=1
            order by s.id desc, sl.occurrence_date, l.week_number, l.week_day_id, l.timeslot_id, sl.part, l.id
            """;
        using var reader = cmd.ExecuteReader();
        string? Text(int i) => reader.IsDBNull(i) ? null : reader.GetString(i);
        DateOnly? Date(int i) => Text(i) is string date
            ? DateOnly.ParseExact(date, "yyyy-MM-dd", CultureInfo.InvariantCulture) : null;
        List<string> Names(int i) => Text(i)?.Split((char)31).ToList() ?? [];
        var result = new List<ScheduleDownloadDto>();
        long? lastPage = null;
        var slots = new List<ScheduleSlotDto>();
        while (reader.Read())
        {
            if (reader.GetInt64(0) != lastPage)
            {
                lastPage = reader.GetInt64(0);
                string target = Text(3) ?? "";
                var owner = new ScheduleOwnerDto(target, Text(5) ?? "", Text(6), Text(7));
                slots = [];
                var page = new ScheduleDownloadPageDto(owner, slots, null)
                {
                    Period = new SchedulePeriodDto(Text(8) ?? "", Date(9), Date(10),
                        reader.IsDBNull(11) ? null : reader.GetInt32(11))
                };
                result.Add(new(reader.GetString(1), reader.GetString(2) == "teacher", target,
                    [page], reader.GetBoolean(4)));
            }

            int week = reader.GetInt32(12), day = reader.GetInt32(13), number = reader.GetInt32(14);
            var date = Date(15);
            string kind = reader.GetString(22);
            var slot = slots.LastOrDefault();
            if (slot == null || slot.Week != week || slot.Day != day || slot.Number != number || slot.Date != date)
            {
                slot = new(week, day, number, reader.GetString(20), kind)
                {
                    Date = date, StartTime = TimeSpan.FromMinutes(reader.GetInt32(16)),
                    EndTime = TimeSpan.FromMinutes(reader.GetInt32(17)),
                    RowSpan = reader.GetInt32(18), IsContinuation = reader.GetBoolean(19)
                };
                slots.Add(slot);
            }
            slot.Lessons.Add(new(reader.GetString(21), LessonTypeNormalizer.Parse(kind), kind, Names(25),
                Names(24), Text(26) ?? "", reader.GetString(23), reader.GetString(28), !reader.GetBoolean(27))
                { LessonId = reader.GetInt32(29) });
        }
        return result;
    }
}
