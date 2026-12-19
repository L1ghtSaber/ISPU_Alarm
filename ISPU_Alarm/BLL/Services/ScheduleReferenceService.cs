using ISPU_Alarm.AppCore.Helpers;
using ISPU_Alarm.AppCore.Interfaces.DTO;
using ISPU_Alarm.AppCore.Interfaces.Repository;
using ISPU_Alarm.AppCore.Interfaces.Services;

namespace ISPU_Alarm.BLL.Services;

public class ScheduleReferenceService : IScheduleReferenceService
{
    private readonly IDbRepositoryFactory _dbFactory;

    public ScheduleReferenceService(IDbRepositoryFactory dbFactory)
    {
        _dbFactory = dbFactory;
    }

    public async Task<List<AcademicUnitDto>> GetAcademicUnitsAsync()
    {
        await using var db = _dbFactory.Create();
        return (await db.AcademicUnits.GetListAsync())
            .OrderBy(a => a.FullName)
            .Select(a => new AcademicUnitDto
            {
                Id = a.Id,
                StudyYear = a.StudyYear,
                SubNumber = a.SubNumber,
                Name = a.Name,
                FullName = a.FullName
            })
            .ToList();
    }

    public async Task<List<TeacherDto>> GetTeachersAsync()
    {
        await using var db = _dbFactory.Create();
        return (await db.Teachers.GetListAsync())
            .OrderBy(t => t.Name)
            .Select(t => new TeacherDto { Id = t.Id, Name = t.Name })
            .ToList();
    }

    public async Task<List<TimeslotDto>> GetTimeslotsAsync()
    {
        await using var db = _dbFactory.Create();
        return (await db.Timeslots.GetListAsync())
            .OrderBy(t => t.Id)
            .Select(t => new TimeslotDto { Id = t.Id, StartTime = t.StartTime, EndTime = t.EndTime })
            .ToList();
    }

    public async Task<List<WeekDayDto>> GetWeekDaysAsync()
    {
        await using var db = _dbFactory.Create();
        return (await db.WeekDays.GetListAsync())
            .OrderBy(w => w.Id)
            .Select(w => new WeekDayDto { Id = w.Id, ShortName = w.ShortName, Name = w.Name })
            .ToList();
    }

    public async Task<List<LessonTypeDto>> GetLessonTypesAsync()
    {
        await using var db = _dbFactory.Create();
        return (await db.LessonTypes.GetListAsync())
            .OrderBy(l => l.Id)
            .Select(l => new LessonTypeDto
            {
                Id = l.Id,
                Name = l.Name,
                DisplayName = LessonTypeLocalizer.ToDisplay(LessonTypeNormalizer.Parse(l.Name))
            })
            .ToList();
    }

    public async Task<List<SubjectDto>> GetSubjectsAsync()
    {
        await using var db = _dbFactory.Create();
        return (await db.Subjects.GetListAsync())
            .OrderBy(s => s.Name)
            .Select(s => new SubjectDto { Id = s.Id, Name = s.Name })
            .ToList();
    }

    public async Task<List<ClassroomDto>> GetClassroomsAsync()
    {
        await using var db = _dbFactory.Create();
        return (await db.Classrooms.GetListAsync())
            .OrderBy(c => c.Name)
            .Select(c => new ClassroomDto { Id = c.Id, Name = c.Name })
            .ToList();
    }
}
