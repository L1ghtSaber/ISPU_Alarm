using ISPU_Alarm.AppCore.Interfaces.Errors;
using ISPU_Alarm.AppCore.DomainModel;
using ISPU_Alarm.AppCore.Interfaces.Repository;
using Microsoft.EntityFrameworkCore;
using ISPU_Alarm.DAL.ApiClients;

namespace ISPU_Alarm.DAL.Repositories;

public class LessonRepository : Repository<Lesson>, ILessonRepository
{
    public LessonRepository(IspuAlarmContext context) : base(context)
    {
    }

    public async Task SavePlacementAsync(Lesson lesson, int semesterId, string? scheduleType)
    {
        await using var transaction = await Context.Database.BeginTransactionAsync();
        try
        {
            // запоминаем исходных владельцев, чтобы не вернуть связь, снятую при повторной загрузке
            await Context.Database.ExecuteSqlRawAsync("drop table if exists temp.PreviousOwner");
            await Context.Database.ExecuteSqlInterpolatedAsync($"""
                create temp table PreviousOwner as
                select academic_unit_id,teacher_id from LessonOwner where lesson_id={lesson.Id}
                """);
            if (lesson.Id != 0)
            {
                scheduleType = await Context.Database.SqlQuery<string>($"""
                    select distinct t.source_label as Value from ScheduleLesson x
                    join Schedule s on s.id=x.schedule_id join ScheduleType t on t.id=s.schedule_type_id
                    where x.lesson_id={lesson.Id} and s.semester_id={semesterId}
                    """).SingleAsync();
            }
            scheduleType ??= "постоянное";
            await Context.SaveChangesAsync();
            await Context.Database.ExecuteSqlInterpolatedAsync($"""
                delete from ScheduleLesson where lesson_id={lesson.Id}
                  and not exists(select 1 from Schedule s join LessonOwner o
                      on o.academic_unit_id is s.academic_unit_id and o.teacher_id is s.teacher_id
                      where s.id=ScheduleLesson.schedule_id and o.lesson_id={lesson.Id})
                """);
            await Context.Database.ExecuteSqlInterpolatedAsync($"""
                create temp table NewOwner as
                select academic_unit_id,teacher_id from LessonOwner where lesson_id={lesson.Id}
                except select academic_unit_id,teacher_id from PreviousOwner
                """);
            await Context.Database.ExecuteSqlInterpolatedAsync($"""
                insert into Schedule(semester_id,source,schedule_type_id,academic_unit_id,teacher_id)
                select {semesterId},{ScheduleSite.Url},t.id,o.academic_unit_id,o.teacher_id
                from NewOwner o cross join ScheduleType t where t.source_label={scheduleType}
                on conflict do nothing
                """);
            await Context.Database.ExecuteSqlInterpolatedAsync($"""
                insert into ScheduleLesson(schedule_id,lesson_id)
                select s.id,{lesson.Id} from NewOwner o join Schedule s
                  on s.academic_unit_id is o.academic_unit_id and s.teacher_id is o.teacher_id
                join ScheduleType t on t.id=s.schedule_type_id
                where s.semester_id={semesterId} and s.source={ScheduleSite.Url}
                  and t.source_label={scheduleType} and s.start_date is null and s.end_date is null
                """);
            if (!await Context.Database.SqlQuery<int>($"""
                select 1 as Value from ScheduleLesson where lesson_id={lesson.Id}
                """).AnyAsync()) throw new AppErrorException(AppErrorCode.LESSON_SCHEDULE_REQUIRED);
            await Context.Database.ExecuteSqlRawAsync("drop table temp.NewOwner");
            await Context.Database.ExecuteSqlRawAsync("drop table temp.PreviousOwner");
            await transaction.CommitAsync();
        }
        finally
        {
            Context.ChangeTracker.Clear();
        }
    }

    public Task<bool> IsImportedAsync(int lessonId)
        => Context.Database.SqlQuery<int>($"select 1 as Value from ScheduleLesson where lesson_id={lessonId} and raw_lesson_id is not null")
            .AnyAsync();

    public override async Task<Lesson?> GetItemAsync(int id)
        => await Context.Lessons
            .Include(l => l.AcademicUnits)
            .Include(l => l.Teachers)
            .Include(l => l.Classrooms)
            .AsSplitQuery()
            .SingleOrDefaultAsync(l => l.Id == id);

    public async Task<List<Lesson>> GetLessonsAsync(
        int? academicUnitId = null,
        int? teacherId = null,
        short weekNumber = 1, int? semesterId = null)
    {
        var visible = Context.Database.SqlQuery<int>($"""
            select distinct a.lesson_id as Value from ActiveScheduleLesson a
            where a.semester_id={semesterId ?? 0}
              and ({academicUnitId ?? 0}=0 or a.academic_unit_id={academicUnitId ?? 0})
              and ({teacherId ?? 0}=0 or a.teacher_id={teacherId ?? 0})
            """);
        IQueryable<Lesson> q = Context.Lessons
            .AsNoTracking()
            .Include(l => l.AcademicUnits)
            .Include(l => l.Teachers)
            .Include(l => l.Classrooms)
            .AsSplitQuery()
            .Where(l => l.WeekNumber == weekNumber && l.UserEvent!.Enabled && visible.Contains(l.Id));

        var lessons = await q
            .OrderBy(l => l.WeekDayId)
            .ThenBy(l => l.TimeslotId)
            .ThenBy(l => l.Id)
            .ToListAsync();
        if (lessons.Count == 0 || !semesterId.HasValue) return lessons;

        var names = await Context.Database.SqlQuery<HistoricalName>($"""
            select 'subject' as Kind, subject_id as Id, name as Name from SubjectHistory where semester_id={semesterId}
            union all select 'teacher',teacher_id,name from TeacherHistory where semester_id={semesterId}
            union all select 'unit',academic_unit_id,name from AcademicUnitHistory where semester_id={semesterId}
            union all select 'room',classroom_id,name from ClassroomHistory where semester_id={semesterId}
            """).ToDictionaryAsync(n => (n.Kind, n.Id), n => n.Name);
        foreach (var lesson in lessons)
        {
            if (lesson.SubjectId is int id && names.TryGetValue(("subject", id), out var subject))
                lesson.Subject = new Subject { Id = id, Name = subject };
            foreach (var unit in lesson.AcademicUnits)
                unit.FullName = names.GetValueOrDefault(("unit", unit.Id), unit.FullName);
            foreach (var teacher in lesson.Teachers)
                teacher.Name = names.GetValueOrDefault(("teacher", teacher.Id), teacher.Name);
            foreach (var room in lesson.Classrooms)
                room.Name = names.GetValueOrDefault(("room", room.Id), room.Name);
        }
        return lessons;
    }

    private sealed class HistoricalName
    {
        public string Kind { get; set; } = "";
        public int Id { get; set; }
        public string Name { get; set; } = "";
    }
}
