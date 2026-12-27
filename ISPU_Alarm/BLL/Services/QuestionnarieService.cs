using ISPU_Alarm.AppCore.Interfaces.Errors;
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
        catch (AppInputException) { }

        return new QuestionnaireDto
        {
            Id = entity.Id,
            Gender = entity.Gender,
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
            BedTime = entity.BedTime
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
                {
                    if (string.IsNullOrWhiteSpace(found.SubNumber))
                        throw new AppInputException(AppErrorCode.INVALID_SUBGROUP);
                    entity.AcademicUnitId = found.Id;
                }
                else
                {
                    var (year, group, subNumber) = QuestionnaireTargetNormalizer.ParseSubgroup(target);
                    var unit = new AcademicUnit
                    {
                        FullName = target, Name = group, StudyYear = year, SubNumber = subNumber
                    };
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

    private static void Validate(QuestionnaireDto dto)
    {
        if (dto.Role is not ("student" or "teacher"))
            throw new AppInputException(AppErrorCode.ROLE_REQUIRED);
        if (new[] { dto.GetReadyMinutes, dto.TravelMinutes, dto.ExtraBeforeLessonMinutes,
                dto.HomeworkIntervalMinutes, dto.SleepMinutes }.Any(v => v is null or < 0 or > 1440))
            throw new AppInputException(AppErrorCode.INVALID_PROFILE_DURATIONS);
        if (new[] { dto.WakeUpTime, dto.LeaveHomeTime, dto.ArriveUniversityTime,
                dto.StartHomeworkTime, dto.BedTime }.Any(v => !QuestionnaireTime.IsClock(v)))
            throw new AppInputException(AppErrorCode.INVALID_PROFILE_TIMES);
        if (QuestionnaireTime.Shift(dto.WakeUpTime!.Value, dto.GetReadyMinutes!.Value) != dto.LeaveHomeTime ||
            QuestionnaireTime.Shift(dto.LeaveHomeTime!.Value, dto.TravelMinutes!.Value) != dto.ArriveUniversityTime ||
            QuestionnaireTime.Shift(dto.BedTime!.Value, dto.SleepMinutes!.Value) != dto.WakeUpTime)
            throw new AppInputException(AppErrorCode.INCONSISTENT_PROFILE_TIMES);
    }

    private static void Apply(QuestionnaireDto dto, Questionnaire entity)
    {
        if (dto.Gender != null) entity.Gender = dto.Gender;
        entity.Role = dto.Role!;
        entity.TravelMinutes = dto.TravelMinutes;
        entity.GetReadyMinutes = dto.GetReadyMinutes;
        entity.ExtraBeforeLessonMinutes = dto.ExtraBeforeLessonMinutes;
        entity.HomeworkIntervalMinutes = dto.HomeworkIntervalMinutes;
        entity.SleepMinutes = dto.SleepMinutes;
        entity.WakeUpTime = dto.WakeUpTime;
        entity.StartHomeworkTime = dto.StartHomeworkTime;
        entity.UpdatedAt = DateTime.UtcNow;
    }
}
