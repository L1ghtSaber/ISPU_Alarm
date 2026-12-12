using ISPU_Alarm.AppCore.DomainModel;
using ISPU_Alarm.AppCore.Helpers;
using ISPU_Alarm.AppCore.Interfaces.DTO;
using ISPU_Alarm.AppCore.Interfaces.Repository;
using ISPU_Alarm.AppCore.Interfaces.Services;

namespace ISPU_Alarm.BLL.Services;

public class ScheduleService : IScheduleService
{
    private readonly IDbRepositoryFactory _dbFactory;
    private readonly IScheduleImporter _importer;

    public ScheduleService(IDbRepositoryFactory dbFactory, IScheduleImporter importer)
    {
        _dbFactory = dbFactory;
        _importer = importer;
    }

    public Task<string> ImportScheduleAsync(IProgress<string> progress)
        => _importer.LoadAsync(progress);

    public async Task<List<AcademicUnitDto>> GetAcademicUnitsAsync()
    {
        await using var db = _dbFactory.Create();
        return (await db.AcademicUnits.GetListAsync())
            .OrderBy(a => a.FullName)
            .Select(a => new AcademicUnitDto
            {
                Id = a.Id,
                StudyYear = a.StudyYear,
                Number = a.Number,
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

    public async Task<List<LessonDto>> GetLessonsAsync(
        int? academicUnitId = null,
        int? teacherId = null,
        short weekNumber = 1)
    {
        await using var db = _dbFactory.Create();
        var lessons = await db.Lessons.GetLessonsAsync(academicUnitId, teacherId, weekNumber);

        var subjects = (await db.Subjects.GetListAsync()).ToDictionary(s => s.Id);
        var lessonTypes = (await db.LessonTypes.GetListAsync()).ToDictionary(t => t.Id);
        var academicUnits = (await db.AcademicUnits.GetListAsync()).ToDictionary(a => a.Id);

        return lessons
            .Select(l =>
            {
                var typeName = l.LessonTypeId.HasValue && lessonTypes.TryGetValue(l.LessonTypeId.Value, out var lt)
                    ? lt.Name
                    : null;
                var normalizedType = LessonTypeNormalizer.Parse(typeName);

                return new LessonDto
                {
                    Id = l.Id,
                    TimeslotId = l.TimeslotId,
                    WeekDayId = l.WeekDayId,
                    WeekNumber = l.WeekNumber,
                    LessonTypeId = l.LessonTypeId,
                    ClassroomIds = l.Classrooms.Select(c => c.Id).OrderBy(id => id).ToList(),
                    AcademicUnitId = l.AcademicUnitId,
                    TeacherIds = l.Teachers.Select(t => t.Id).OrderBy(id => id).ToList(),
                    SubjectId = l.SubjectId,
                    Note = l.Note,
                    SubjectName = l.SubjectId.HasValue && subjects.TryGetValue(l.SubjectId.Value, out var s)
                        ? s.Name
                        : null,
                    TeacherName = string.Join(", ", l.Teachers.OrderBy(t => t.Name).Select(t => t.Name)
                        .Where(n => !string.IsNullOrWhiteSpace(n))),
                    ClassroomName = string.Join(", ", l.Classrooms.OrderBy(c => c.Name).Select(c => c.Name)),
                    LessonTypeName = typeName,
                    NormLessonTypeDto = MapLessonType(normalizedType),
                    LessonTypeDisplayName = LessonTypeLocalizer.ToDisplay(normalizedType),
                    AcademicUnitDisplay = l.AcademicUnitId.HasValue &&
                                          academicUnits.TryGetValue(l.AcademicUnitId.Value, out var au)
                        ? au.Display
                        : null
                };
            })
            .ToList();
    }

    public async Task<LessonDto> AddLessonAsync(LessonDto lesson)
    {
        await using var db = _dbFactory.Create();
        string title = "Занятие";
        if (lesson.SubjectId.HasValue)
        {
            var subject = await db.Subjects.GetItemAsync(lesson.SubjectId.Value);
            if (subject is not null) title = subject.Name;
        }

        var entity = new Lesson
        {
            UserEvent = new UserEvent { Title = title }
        };

        await ApplyAsync(db, lesson, entity);
        await db.Lessons.CreateAsync(entity);
        await db.SaveAsync();

        lesson.Id = entity.Id;
        return lesson;
    }

    public async Task UpdateLessonAsync(LessonDto lesson)
    {
        await using var db = _dbFactory.Create();
        var existing = await db.Lessons.GetItemAsync(lesson.Id)
                       ?? throw new InvalidOperationException($"Lesson with id={lesson.Id} not found");

        await ApplyAsync(db, lesson, existing);

        var ue = await db.UserEvents.GetItemAsync(lesson.Id);
        if (ue is not null)
        {
            var subject = lesson.SubjectId.HasValue
                ? await db.Subjects.GetItemAsync(lesson.SubjectId.Value)
                : null;
            ue.Title = subject?.Name ?? "Занятие";
            ue.UpdatedAt = DateTime.UtcNow;
        }

        await db.SaveAsync();
    }

    public async Task DeleteLessonAsync(int lessonId)
    {
        await using var db = _dbFactory.Create();
        var ue = await db.UserEvents.GetItemAsync(lessonId);
        if (ue is not null)
        {
            await db.UserEvents.DeleteAsync(lessonId);
            await db.SaveAsync();
            return;
        }

        await db.Lessons.DeleteAsync(lessonId);
        await db.SaveAsync();
    }

    private static NormLessonTypeDto MapLessonType(NormLessonType type) => type switch
    {
        NormLessonType.LECTURE => NormLessonTypeDto.LECTURE,
        NormLessonType.SEMINAR => NormLessonTypeDto.SEMINAR,
        NormLessonType.LAB => NormLessonTypeDto.LAB,
        NormLessonType.CREDIT => NormLessonTypeDto.CREDIT,
        NormLessonType.EXAM => NormLessonTypeDto.EXAM,
        _ => NormLessonTypeDto.OTHER
    };

    private async Task ApplyAsync(IDbRepository db, LessonDto dto, Lesson entity)
    {
        var teachers = new List<Teacher>();
        foreach (var id in dto.TeacherIds.Distinct())
            teachers.Add(await db.Teachers.GetItemAsync(id)
                         ?? throw new InvalidOperationException($"Teacher with id={id} not found"));

        var classrooms = new List<Classroom>();
        foreach (var id in dto.ClassroomIds.Distinct())
            classrooms.Add(await db.Classrooms.GetItemAsync(id)
                           ?? throw new InvalidOperationException($"Classroom with id={id} not found"));

        entity.TimeslotId = dto.TimeslotId;
        entity.WeekDayId = dto.WeekDayId;
        entity.WeekNumber = dto.WeekNumber;
        entity.LessonTypeId = dto.LessonTypeId;
        entity.AcademicUnitId = dto.AcademicUnitId;
        entity.SubjectId = dto.SubjectId;
        entity.Note = string.IsNullOrWhiteSpace(dto.Note) ? null : dto.Note.Trim();

        foreach (var teacher in entity.Teachers.Where(t => !dto.TeacherIds.Contains(t.Id)).ToList())
            entity.Teachers.Remove(teacher);
        foreach (var teacher in teachers.Where(t => !entity.Teachers.Any(x => x.Id == t.Id)))
            entity.Teachers.Add(teacher);

        foreach (var classroom in entity.Classrooms.Where(c => !dto.ClassroomIds.Contains(c.Id)).ToList())
            entity.Classrooms.Remove(classroom);
        foreach (var classroom in classrooms.Where(c => !entity.Classrooms.Any(x => x.Id == c.Id)))
            entity.Classrooms.Add(classroom);
    }
}
