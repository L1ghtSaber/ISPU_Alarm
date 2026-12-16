using ISPU_Alarm.AppCore.DomainModel;
using ISPU_Alarm.AppCore.Helpers;
using ISPU_Alarm.AppCore.Interfaces.DTO;
using ISPU_Alarm.AppCore.Interfaces.Repository;
using ISPU_Alarm.AppCore.Interfaces.Services;

namespace ISPU_Alarm.BLL.Services;

public class QuestionnaireService : IQuestionnaireService
{
    private readonly IDbRepositoryFactory _dbFactory;

    public QuestionnaireService(IDbRepositoryFactory dbFactory)
    {
        _dbFactory = dbFactory;
    }

    public async Task<QuestionnaireDto> GetAsync()
    {
        await using var db = _dbFactory.Create();
        var entity = (await db.Questionnaires.GetListAsync()).FirstOrDefault(q => q.Id == 1);
        if (entity is null)
            return new QuestionnaireDto { Id = 1 };

        bool student = entity.Role == "student";
        string? raw = student && entity.AcademicUnitId.HasValue
            ? (await db.AcademicUnits.GetItemAsync(entity.AcademicUnitId.Value))?.Display
            : entity.Role == "teacher" && entity.TeacherId.HasValue
                ? (await db.Teachers.GetItemAsync(entity.TeacherId.Value))?.Name : null;
        string target = raw ?? QuestionnaireTargetNormalizer.EmptyTarget;
        try { target = QuestionnaireTargetNormalizer.Normalize(target, student); }
        catch (ArgumentException) { }

        return new QuestionnaireDto
        {
            Id = entity.Id,
            Role = entity.Role,
            IsSaved = entity.Role is "student" or "teacher",
            TargetText = target,
            AcademicUnitId = entity.AcademicUnitId,
            TeacherId = entity.TeacherId,
            TravelMinutes = entity.TravelMinutes,
            GetReadyMinutes = entity.GetReadyMinutes,
            ExtraBeforeLessonMinutes = entity.ExtraBeforeLessonMinutes,
            HomeworkIntervalMinutes = entity.HomeworkIntervalMinutes,
            SleepMinutes = entity.SleepMinutes,
            WakeUpTime = entity.WakeUpTime,
            LeaveHomeTime = entity.LeaveHomeTime,
            ArriveUniversityTime = entity.ArriveUniversityTime,
            StartHomeworkTime = entity.StartHomeworkTime,
            BedTime = entity.BedTime ?? (entity.WakeUpTime.HasValue && entity.SleepMinutes.HasValue
                ? QuestionnaireTime.Shift(entity.WakeUpTime.Value, -entity.SleepMinutes.Value) : null),
            LastAcademicUnitId = entity.LastAcademicUnitId,
            LastTeacherId = entity.LastTeacherId
        };
    }

    public async Task SaveAsync(QuestionnaireDto dto)
    {
        Validate(dto);
        bool student = dto.Role == "student";
        await using var db = _dbFactory.Create();
        var entity = await db.Questionnaires.GetItemAsync(1);
        bool isNew = entity is null;
        entity ??= new Questionnaire { Id = 1 };

        var raw = dto.TargetText;
        if (raw is null)
        {
            raw = student && dto.AcademicUnitId.HasValue
                ? (await db.AcademicUnits.GetItemAsync(dto.AcademicUnitId.Value))?.Display
                : !student && dto.TeacherId.HasValue
                    ? (await db.Teachers.GetItemAsync(dto.TeacherId.Value))?.Name : null;
            raw ??= QuestionnaireTargetNormalizer.EmptyTarget;
        }
        var target = QuestionnaireTargetNormalizer.Normalize(raw, student);
        Apply(dto, entity);
        entity.AcademicUnitId = null;
        entity.TeacherId = null;
        entity.AcademicUnit = null;
        entity.Teacher = null;

        if (target != QuestionnaireTargetNormalizer.EmptyTarget)
        {
            if (student)
            {
                var units = await db.AcademicUnits.GetListAsync();
                var found = units.FirstOrDefault(u => string.Equals(u.Display, raw.Trim(), StringComparison.OrdinalIgnoreCase))
                    ?? units.FirstOrDefault(u => QuestionnaireTargetNormalizer.Equivalent(u.Display, target, true));
                if (found is not null)
                    entity.AcademicUnitId = found.Id;
                else
                {
                    var unit = new AcademicUnit { FullName = target, Name = target, StudyYear = (short)(target[0] - '0') };
                    await db.AcademicUnits.CreateAsync(unit);
                    entity.AcademicUnit = unit;
                }
            }
            else
            {
                var teachers = await db.Teachers.GetListAsync();
                var found = teachers.FirstOrDefault(t => string.Equals(t.Name, raw.Trim(), StringComparison.OrdinalIgnoreCase))
                    ?? teachers.FirstOrDefault(t => QuestionnaireTargetNormalizer.Equivalent(t.Name, target, false));
                if (found is not null)
                    entity.TeacherId = found.Id;
                else
                {
                    var teacher = new Teacher { Name = target };
                    await db.Teachers.CreateAsync(teacher);
                    entity.Teacher = teacher;
                }
            }
        }

        if (isNew) await db.Questionnaires.CreateAsync(entity);
        await db.SaveAsync();
        dto.IsSaved = true;
        dto.TargetText = target;
        dto.AcademicUnitId = entity.AcademicUnitId;
        dto.TeacherId = entity.TeacherId;
    }

    public async Task UpdateLastScheduleViewAsync(int? academicUnitId, int? teacherId)
    {
        await using var db = _dbFactory.Create();
        var entity = await db.Questionnaires.GetItemAsync(1);
        if (entity is null || entity.Role is not ("student" or "teacher")) return;
        if (academicUnitId.HasValue) entity.LastAcademicUnitId = academicUnitId;
        if (teacherId.HasValue) entity.LastTeacherId = teacherId;
        entity.UpdatedAt = DateTime.UtcNow;
        await db.SaveAsync();
    }

    private static void Validate(QuestionnaireDto dto)
    {
        if (dto.Role is not ("student" or "teacher"))
            throw new ArgumentException("Выберите роль.");
        if (new[] { dto.GetReadyMinutes, dto.TravelMinutes, dto.ExtraBeforeLessonMinutes,
                dto.HomeworkIntervalMinutes, dto.SleepMinutes }.Any(v => v is null or < 0 or > 1440))
            throw new ArgumentException("Укажите все длительности от 0 до 1440 минут.");
        if (new[] { dto.WakeUpTime, dto.LeaveHomeTime, dto.ArriveUniversityTime,
                dto.StartHomeworkTime, dto.BedTime }.Any(v => !QuestionnaireTime.IsClock(v)))
            throw new ArgumentException("Укажите всё время в формате ЧЧ:ММ.");
        if (QuestionnaireTime.Shift(dto.WakeUpTime!.Value, dto.GetReadyMinutes!.Value) != dto.LeaveHomeTime ||
            QuestionnaireTime.Shift(dto.LeaveHomeTime!.Value, dto.TravelMinutes!.Value) != dto.ArriveUniversityTime ||
            QuestionnaireTime.Shift(dto.BedTime!.Value, dto.SleepMinutes!.Value) != dto.WakeUpTime)
            throw new ArgumentException("Проверьте согласованность времени анкеты.");
    }

    private static void Apply(QuestionnaireDto dto, Questionnaire entity)
    {
        entity.Role = dto.Role;
        entity.TravelMinutes = dto.TravelMinutes;
        entity.GetReadyMinutes = dto.GetReadyMinutes;
        entity.ExtraBeforeLessonMinutes = dto.ExtraBeforeLessonMinutes;
        entity.HomeworkIntervalMinutes = dto.HomeworkIntervalMinutes;
        entity.SleepMinutes = dto.SleepMinutes;
        entity.WakeUpTime = dto.WakeUpTime;
        entity.LeaveHomeTime = dto.LeaveHomeTime;
        entity.ArriveUniversityTime = dto.ArriveUniversityTime;
        entity.StartHomeworkTime = dto.StartHomeworkTime;
        entity.BedTime = dto.BedTime;
        entity.UpdatedAt = DateTime.UtcNow;
    }
}
