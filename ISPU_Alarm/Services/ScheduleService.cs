using ISPU_Alarm.Models;
using Microsoft.EntityFrameworkCore;

namespace ISPU_Alarm.Services;

public class ScheduleService
{
    // справочные методы
    public async Task<List<AcademicUnit>> GetAcademicUnitsAsync()
    {
        await using var db = new IspuAlarmContext();
        return await db.AcademicUnits
            .OrderBy(a => a.FullName)
            .ToListAsync();
    }

    public async Task<List<Teacher>> GetTeachersAsync()
    {
        await using var db = new IspuAlarmContext();
        return await db.Teachers
            .OrderBy(t => t.Name)
            .ToListAsync();
    }

    public async Task<List<Timeslot>> GetTimeslotsAsync()
    {
        await using var db = new IspuAlarmContext();
        return await db.Timeslots.OrderBy(t => t.Id).ToListAsync();
    }

    public async Task<List<WeekDay>> GetWeekDaysAsync()
    {
        await using var db = new IspuAlarmContext();
        return await db.WeekDays.OrderBy(w => w.Id).ToListAsync();
    }

    public async Task<List<LessonType>> GetLessonTypesAsync()
    {
        await using var db = new IspuAlarmContext();
        return await db.LessonTypes.OrderBy(l => l.Id).ToListAsync();
    }

    public async Task<List<Subject>> GetSubjectsAsync()
    {
        await using var db = new IspuAlarmContext();
        return await db.Subjects.OrderBy(s => s.Name).ToListAsync();
    }

    public async Task<List<Classroom>> GetClassroomsAsync()
    {
        await using var db = new IspuAlarmContext();
        return await db.Classrooms.OrderBy(c => c.Name).ToListAsync();
    }

    public async Task<List<Lesson>> GetLessonsAsync(
        int? academicUnitId = null,
        int? teacherId = null,
        short weekNumber = 1)
    {
        await using var db = new IspuAlarmContext();

        // типа JOIN
        // жадная загрузка навигационных свойств (чтобы не было много запросов и поля != null)
        IQueryable<Lesson> q = db.Lessons
            .Include(l => l.Subject)
            .Include(l => l.Teacher)
            .Include(l => l.Classroom)
            .Include(l => l.LessonType)
            .Include(l => l.Timeslot)
            .Include(l => l.WeekDay)
            .Include(l => l.AcademicUnit)
            .Where(l => l.WeekNumber == weekNumber);

        // отдельно для групп/преподавателей в зависимости от того, кто запрашивает
        if (academicUnitId.HasValue)
            q = q.Where(l => l.AcademicUnitId == academicUnitId.Value);

        if (teacherId.HasValue)
            q = q.Where(l => l.TeacherId == teacherId.Value);

        return await q
            .OrderBy(l => l.WeekDayId)
            .ThenBy(l => l.TimeslotId)
            .ToListAsync();
    }

    public async Task<Lesson> AddLessonAsync(Lesson lesson)
    {
        await using var db = new IspuAlarmContext();

        string title = "Занятие";
        if (lesson.SubjectId.HasValue)
        {
            var subject = await db.Subjects.FindAsync(lesson.SubjectId.Value);
            if (subject is not null) title = subject.Name;
        }

        var ue = new UserEvent { Title = title };
        db.UserEvents.Add(ue);
        await db.SaveChangesAsync();

        lesson.Id = ue.Id;
        db.Lessons.Add(lesson);
        await db.SaveChangesAsync();
        return lesson;
    }

    public async Task UpdateLessonAsync(Lesson lesson)
    {
        await using var db = new IspuAlarmContext();

        var existing = await db.Lessons.FindAsync(lesson.Id)
                       ?? throw new InvalidOperationException(
                           $"Lesson with id={lesson.Id} not found");

        // только скалярные поля копируем, а навигационные свойства подгрузятся потом
        // короче, раньше расписание при нажатии "Обновить" не обновлялось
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

    public async Task DeleteLessonAsync(int lessonId)
    {
        await using var db = new IspuAlarmContext();

        var ue = await db.UserEvents.FindAsync(lessonId);
        if (ue is not null)
        {
            db.UserEvents.Remove(ue);
            await db.SaveChangesAsync();
            return;
        }

        var l = await db.Lessons.FindAsync(lessonId);
        if (l is null) return;
        db.Lessons.Remove(l);
        await db.SaveChangesAsync();
    }
    
    public class DTO_WD_TS
    {
        public short WD { get; set; }
        public short TS { get; set; }
        public string Subject { get; set; }

        public DTO_WD_TS(short WD, short TS, string Subject)
        {
            this.WD = WD;
            this.TS = TS;
            this.Subject = Subject;
        }
    }
    
    public async Task<List<DTO_WD_TS>> GetLessonsByDay()
    {
        await using var db = new IspuAlarmContext();
        List<DTO_WD_TS> rows = await db.Lessons
            .Where(l => l.WeekDayId == 0)
            .Include(l => l.Subject)
            .Select(l => new DTO_WD_TS((short) l.WeekDayId, (short) l.TimeslotId, l.Subject.Name))
            .Take(7)
            .ToListAsync();
    
        return rows.ToList();
    }
    public async Task<List<(string Teacher, int Count)>> GetTeacherWorkloadAsync()
    {
        await using var db = new IspuAlarmContext();
        var rows = await db.Teachers
            .Select(t => new { t.Name, Count = t.Lessons.Count })
            .OrderByDescending(x => x.Count)
            .ThenBy(x => x.Name)
            .Take(5)
            .ToListAsync();
    
        return rows
            .Select(x => (x.Name ?? "XX", x.Count))
            .ToList();
    }
}