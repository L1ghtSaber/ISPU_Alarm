using ISPU_Alarm.AppCore.Interfaces.Errors;
using ISPU_Alarm.AppCore.DomainModel;
using ISPU_Alarm.AppCore.Helpers;
using ISPU_Alarm.AppCore.Interfaces.DTO;
using ISPU_Alarm.AppCore.Interfaces.Repository;
using ISPU_Alarm.AppCore.Interfaces.Services;
using ISPU_Alarm.AppCore.Enums;

namespace ISPU_Alarm.BLL.Services;

public class ScheduleService : IScheduleService
{
    private readonly IDbRepositoryFactory _dbFactory;

    public ScheduleService(IDbRepositoryFactory dbFactory)
    {
        _dbFactory = dbFactory;
    }

    public async Task<CalendarDto> GetCalendarAsync(DateOnly start, int days,
        SemesterDto? semester = null, IReadOnlyList<ScheduleDownloadDto>? sources = null,
        IReadOnlyList<ScheduleDownloadDto>? mine = null)
    {
        if (days is not (3 or 7 or 14) || start.Year is < 2 or > 9998)
            throw new AppInputException(AppErrorCode.INVALID_SCHEDULE_PERIOD);
        await using var db = _dbFactory.Create();
        var slots = (await db.Timeslots.GetListAsync()).OrderBy(s => s.Id).ToList();
        if (slots.Count != 7 || slots.Where((s, i) => s.Id != i + 1 || s.EndTime <= s.StartTime ||
            (i > 0 && s.StartTime < slots[i - 1].EndTime)).Any())
            throw new AppErrorException(AppErrorCode.INVALID_LESSON_TIMES);
        var rows = new List<CalendarRowDto>();
        void Hour(int hour) => rows.Add(new(null, TimeSpan.FromHours(hour), TimeSpan.FromHours(hour + 1)));
        for (int hour = 4; hour < 8; hour++) Hour(hour);
        rows.AddRange(slots.Select(s => new CalendarRowDto(s.Id, s.StartTime, s.EndTime)));
        for (int hour = 21; hour < 28; hour++) Hour(hour);
        var from = start.ToDateTime(new TimeOnly(4, 0));
        var events = await db.ScheduleView.GetCalendarEventsAsync();
        var rules = await db.ScheduleView.GetAlarmRulesAsync();
        var pauses = rules.Count == 0 ? new List<EventPause>() : await db.ScheduleView.GetAlarmPausesAsync();
        return PersonalCalendar.Build(rows, events, rules, pauses, from, from.AddDays(days),
            semester, sources ?? [], mine ?? []);
    }

    public async Task<ScheduleViewDto> GetScheduleViewAsync()
    {
        await using var db = _dbFactory.Create();
        return await db.ScheduleView.GetAsync();
    }

    public async Task UpdateLastScheduleViewAsync(int? academicUnitId, int? teacherId)
    {
        if (!academicUnitId.HasValue && !teacherId.HasValue) return;
        await using var db = _dbFactory.Create();
        if (await db.Questionnaires.GetItemAsync(1) == null) return;
        if (academicUnitId is int id)
        {
            var unit = await db.AcademicUnits.GetItemAsync(id);
            if (string.IsNullOrWhiteSpace(unit?.SubNumber))
                throw new AppInputException(AppErrorCode.SELECT_SUBGROUP);
        }
        await db.ScheduleView.SetLastOwnerAsync(academicUnitId, teacherId);
        await db.SaveAsync();
    }

    public async Task<List<SemesterDto>> GetSemestersAsync()
    {
        await using var db = _dbFactory.Create();
        var today = DateOnly.FromDateTime(DateTime.Today);
        return (await db.ScheduleView.GetSemestersAsync())
            .Select(s => SemesterCalendar.Describe(s, today)).ToList();
    }

    public async Task<List<LessonDto>> GetLessonsAsync(
        int? academicUnitId = null,
        int? teacherId = null,
        short weekNumber = 1)
    {
        await using var db = _dbFactory.Create();
        var semesterId = await SemesterCalendar.SelectedAsync(db.ScheduleView);
        var lessons = await db.Lessons.GetLessonsAsync(academicUnitId, teacherId, weekNumber, semesterId);

        var subjects = (await db.Subjects.GetListAsync()).ToDictionary(s => s.Id);
        var lessonTypes = (await db.LessonTypes.GetListAsync()).ToDictionary(t => t.Id);

        return lessons
            .Select(l =>
            {
                var typeName = l.LessonTypeId.HasValue &&
                               lessonTypes.TryGetValue(l.LessonTypeId.Value, out var lt)
                    ? lt.Name
                    : null;
                
                return new LessonDto
                {
                    Id = l.Id,
                    SemesterId = semesterId,
                    TimeslotId = l.TimeslotId,
                    WeekDayId = l.WeekDayId,
                    WeekNumber = l.WeekNumber,
                    LessonTypeId = l.LessonTypeId,
                    ClassroomIds = l.Classrooms
                        .Select(c => c.Id)
                        .OrderBy(id => id)
                        .ToList(),
                    AcademicUnitIds = l.AcademicUnits.Select(a => a.Id).OrderBy(id => id).ToList(),
                    TeacherIds = l.Teachers
                        .Select(t => t.Id)
                        .OrderBy(id => id)
                        .ToList(),
                    SubjectId = l.SubjectId,
                    Note = l.Note,
                    SubjectName = l.IsPartial ? l.SourceText : l.Subject?.Name ?? (l.SubjectId.HasValue &&
                                  subjects.TryGetValue(l.SubjectId.Value, out var s)
                        ? s.Name
                        : null),
                    TeacherName = string.Join(", ", l.Teachers
                        .OrderBy(t => t.Name)
                        .Select(t => t.Name)
                        .Where(n => !string.IsNullOrWhiteSpace(n))),
                    ClassroomName = string.Join(", ", l.Classrooms
                        .OrderBy(c => c.Name)
                        .Select(c => c.Name)),
                    LessonTypeName = typeName,
                    NormalizedType = LessonTypeNormalizer.Parse(typeName ?? ""),
                    AcademicUnitDisplay = string.Join(", ", l.AcademicUnits
                        .Select(u => u.Display).OrderBy(name => name))
                };
            })
            .ToList();
    }

    public async Task<LessonDto> AddLessonAsync(LessonDto lesson)
    {
        ValidateLesson(lesson);
        await using var db = _dbFactory.Create();
        string title = "Занятие";
        if (lesson.SubjectId.HasValue)
        {
            var subject = await db.Subjects.GetItemAsync(lesson.SubjectId.Value);
            if (subject is not null) title = subject.Name;
        }

        var entity = new Lesson
        {
            UserEvent = new UserEvent { Kind = EventKind.LESSON, Title = title }
        };

        await ApplyAsync(db, lesson, entity);
        await db.Lessons.CreateAsync(entity);
        await SavePlacementAsync(db, lesson, entity);

        lesson.Id = entity.Id;
        return lesson;
    }

    public async Task UpdateLessonAsync(LessonDto lesson)
    {
        ValidateLesson(lesson);
        await using var db = _dbFactory.Create();
        var existing = await db.Lessons.GetItemAsync(lesson.Id)
                       ?? throw new AppErrorException(AppErrorCode.LESSON_ID_NOT_FOUND, lesson.Id);

        await ApplyAsync(db, lesson, existing);

        var ue = await db.UserEvents.GetItemAsync(lesson.Id);
        if (ue?.Kind != EventKind.LESSON) throw new AppErrorException(AppErrorCode.EVENT_NOT_LESSON);
        var subject = lesson.SubjectId.HasValue
            ? await db.Subjects.GetItemAsync(lesson.SubjectId.Value)
            : null;
        ue.Title = subject?.Name ?? "Занятие";
        ue.UpdatedAt = DateTime.UtcNow;

        await SavePlacementAsync(db, lesson, existing);
    }

    private static async Task SavePlacementAsync(IDbRepository db, LessonDto dto, Lesson entity)
    {
        int semester = dto.SemesterId ?? await SemesterCalendar.SelectedAsync(db.ScheduleView)
            ?? throw new AppInputException(AppErrorCode.SEMESTER_REQUIRED);
        await db.Lessons.SavePlacementAsync(entity, semester, dto.ScheduleType?.Trim());
    }

    public async Task DeleteLessonAsync(int lessonId)
    {
        await using var db = _dbFactory.Create();
        var lesson = await db.Lessons.GetItemAsync(lessonId);
        if (lesson == null) throw new AppErrorException(AppErrorCode.LESSON_NOT_FOUND);
        var ue = await db.UserEvents.GetItemAsync(lessonId);
        if (ue?.Kind != EventKind.LESSON)
            throw new AppErrorException(AppErrorCode.EVENT_NOT_LESSON);

        if (await db.Lessons.IsImportedAsync(lessonId))
        {
            // сохраняем историю импорта и внешние ссылки
            ue.Enabled = false;
            ue.UpdatedAt = DateTime.UtcNow;
        }
        else await db.UserEvents.DeleteAsync(lessonId);
        await db.SaveAsync();
    }

    private static void ValidateLesson(LessonDto lesson)
    {
        ArgumentNullException.ThrowIfNull(lesson);
        if (lesson.AcademicUnitIds == null || lesson.TeacherIds == null ||
            lesson.AcademicUnitIds.Count + lesson.TeacherIds.Count == 0 ||
            lesson.AcademicUnitIds.Any(id => id <= 0) || lesson.TeacherIds.Any(id => id <= 0))
            throw new AppInputException(AppErrorCode.GROUP_OR_TEACHER_REQUIRED);
        if (lesson.WeekDayId is not (>= 1 and <= 7) || lesson.TimeslotId is not (>= 1 and <= 7)
            || lesson.WeekNumber is not (1 or 2))
            throw new AppInputException(AppErrorCode.LESSON_TIME_REQUIRED);
    }

    private async Task ApplyAsync(IDbRepository db, LessonDto dto, Lesson entity)
    {
        var teachers = new List<Teacher>();
        foreach (var id in dto.TeacherIds.Distinct())
            teachers.Add(await db.Teachers.GetItemAsync(id)
                         ?? throw new AppErrorException(AppErrorCode.TEACHER_ID_NOT_FOUND, id));

        var classrooms = new List<Classroom>();
        foreach (var id in dto.ClassroomIds.Distinct())
            classrooms.Add(await db.Classrooms.GetItemAsync(id)
                           ?? throw new AppErrorException(AppErrorCode.CLASSROOM_ID_NOT_FOUND, id));

        entity.TimeslotId = dto.TimeslotId!.Value;
        entity.WeekDayId = dto.WeekDayId!.Value;
        entity.WeekNumber = dto.WeekNumber!.Value;
        entity.LessonTypeId = dto.LessonTypeId;
        var units = new List<AcademicUnit>();
        foreach (var id in dto.AcademicUnitIds.Distinct())
            units.Add(await db.AcademicUnits.GetItemAsync(id)
                      ?? throw new AppErrorException(AppErrorCode.GROUP_ID_NOT_FOUND, id));

        foreach (var unit in entity.AcademicUnits.Where(u => !dto.AcademicUnitIds.Contains(u.Id)).ToList())
            entity.AcademicUnits.Remove(unit);
        foreach (var unit in units.Where(u => !entity.AcademicUnits.Any(x => x.Id == u.Id)))
            entity.AcademicUnits.Add(unit);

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
