using ISPU_Alarm.LayerBusinessLogic.Interfaces;
using ISPU_Alarm.LayerBusinessLogic.Models;
using Microsoft.EntityFrameworkCore;

namespace ISPU_Alarm.LayerDataAccess.Repositories;

public class LessonRepository : ILessonRepository
{
    public async Task<List<Lesson>> GetLessonsAsync(int? academicUnitId = null, int? teacherId = null, short weekNumber = 1)
    {
        await using var db = new IspuAlarmContext();

        IQueryable<Lesson> q = db.Lessons
            .Include(l => l.Subject)
            .Include(l => l.Teacher)
            .Include(l => l.Classroom)
            .Include(l => l.LessonType)
            .Include(l => l.Timeslot)
            .Include(l => l.WeekDay)
            .Include(l => l.AcademicUnit)
            .Where(l => l.WeekNumber == weekNumber);

        if (academicUnitId.HasValue)
            q = q.Where(l => l.AcademicUnitId == academicUnitId.Value);

        if (teacherId.HasValue)
            q = q.Where(l => l.TeacherId == teacherId.Value);

        return await q
            .OrderBy(l => l.WeekDayId)
            .ThenBy(l => l.TimeslotId)
            .ToListAsync();
    }

    public async Task AddAsync(Lesson lesson)
    {
        await using var db = new IspuAlarmContext();
        db.Lessons.Add(lesson);
        await db.SaveChangesAsync();
    }

    public async Task UpdateAsync(Lesson lesson)
    {
        await using var db = new IspuAlarmContext();

        var existing = await db.Lessons.FindAsync(lesson.Id)
                       ?? throw new InvalidOperationException($"Lesson with id={lesson.Id} not found");

        existing.TimeslotId = lesson.TimeslotId;
        existing.WeekDayId = lesson.WeekDayId;
        existing.WeekNumber = lesson.WeekNumber;
        existing.LessonTypeId = lesson.LessonTypeId;
        existing.ClassroomId = lesson.ClassroomId;
        existing.AcademicUnitId = lesson.AcademicUnitId;
        existing.TeacherId = lesson.TeacherId;
        existing.SubjectId = lesson.SubjectId;

        await db.SaveChangesAsync();
    }

    public async Task<Lesson?> FindAsync(int id)
    {
        await using var db = new IspuAlarmContext();
        return await db.Lessons.FindAsync(id);
    }

    public async Task DeleteAsync(int id)
    {
        await using var db = new IspuAlarmContext();
        var l = await db.Lessons.FindAsync(id);
        if (l is null) return;
        db.Lessons.Remove(l);
        await db.SaveChangesAsync();
    }
}