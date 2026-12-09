using ISPU_Alarm.AppCore.DomainModel;
using ISPU_Alarm.AppCore.Interfaces.Repository;
using Microsoft.EntityFrameworkCore;

namespace ISPU_Alarm.DAL.Repositories;

public class LessonRepository : Repository<Lesson>, ILessonRepository
{
    public LessonRepository(IspuAlarmContext context) : base(context)
    {
    }

    public override async Task<Lesson?> GetItemAsync(int id)
        => await Context.Lessons
            .Include(l => l.Teachers)
            .Include(l => l.Classrooms)
            .SingleOrDefaultAsync(l => l.Id == id);

    public async Task<List<Lesson>> GetLessonsAsync(
        int? academicUnitId = null,
        int? teacherId = null,
        short weekNumber = 1)
    {
        IQueryable<Lesson> q = Context.Lessons
            .AsNoTracking()
            .Include(l => l.Teachers)
            .Include(l => l.Classrooms)
            .AsSplitQuery()
            .Where(l => l.WeekNumber == weekNumber);

        if (academicUnitId.HasValue)
            q = q.Where(l => l.AcademicUnitId == academicUnitId.Value);

        if (teacherId.HasValue)
            q = q.Where(l => l.Teachers.Any(t => t.Id == teacherId.Value));

        return await q
            .OrderBy(l => l.WeekDayId)
            .ThenBy(l => l.TimeslotId)
            .ThenBy(l => l.Id)
            .ToListAsync();
    }
}
