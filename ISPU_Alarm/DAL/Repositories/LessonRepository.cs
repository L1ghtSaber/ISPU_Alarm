using ISPU_Alarm.AppCore.DomainModel;
using ISPU_Alarm.AppCore.Interfaces.Repository;
using Microsoft.EntityFrameworkCore;

namespace ISPU_Alarm.DAL.Repositories;

public class LessonRepository : Repository<Lesson>, ILessonRepository
{
    public LessonRepository(IspuAlarmContext context) : base(context)
    {
    }

    public Task<bool> IsImportedAsync(int lessonId)
        => Context.Database.SqlQuery<int>($"select 1 as Value from ScheduleLesson where lesson_id={lessonId}")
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
        short weekNumber = 1)
    {
        var visible = Context.Database.SqlQueryRaw<int>("""
            select l.id as Value from Lesson l
            where not exists (select 1 from ScheduleLesson sl join RAW_Lesson r on r.id=sl.raw_lesson_id
                              where sl.lesson_id=l.id and r.page_id is not null)
               or exists (select 1 from ActiveScheduleLesson a where a.lesson_id=l.id
                          and a.semester_id=coalesce((select semester_id from ScheduleViewState where id=1),
                              a.semester_id))
            """);
        IQueryable<Lesson> q = Context.Lessons
            .AsNoTracking()
            .Include(l => l.AcademicUnits)
            .Include(l => l.Teachers)
            .Include(l => l.Classrooms)
            .AsSplitQuery()
            .Where(l => l.WeekNumber == weekNumber && l.UserEvent!.Enabled && visible.Contains(l.Id));

        if (academicUnitId.HasValue)
            q = q.Where(l => Context.UnitLessons.Any(u =>
                u.UnitId == academicUnitId.Value && u.LessonId == l.Id));

        if (teacherId.HasValue)
            q = q.Where(l => l.Teachers.Any(t => t.Id == teacherId.Value));

        return await q
            .OrderBy(l => l.WeekDayId)
            .ThenBy(l => l.TimeslotId)
            .ThenBy(l => l.Id)
            .ToListAsync();
    }
}
