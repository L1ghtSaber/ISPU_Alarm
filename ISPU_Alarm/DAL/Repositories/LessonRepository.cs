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
