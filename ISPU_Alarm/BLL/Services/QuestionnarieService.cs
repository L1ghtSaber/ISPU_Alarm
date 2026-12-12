using ISPU_Alarm.AppCore.DomainModel;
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

        return new QuestionnaireDto
        {
            Id = entity.Id,
            Role = entity.Role,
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
            LastAcademicUnitId = entity.LastAcademicUnitId,
            LastTeacherId = entity.LastTeacherId
        };
    }

    public async Task SaveAsync(QuestionnaireDto dto)
    {
        await using var db = _dbFactory.Create();
        var entity = await db.Questionnaires.GetItemAsync(1);
        if (entity is null)
        {
            entity = new Questionnaire { Id = 1 };
            Apply(dto, entity);
            await db.Questionnaires.CreateAsync(entity);
        }
        else
        {
            Apply(dto, entity);
        }

        await db.SaveAsync();
    }

    public async Task UpdateLastScheduleViewAsync(int? academicUnitId, int? teacherId)
    {
        await using var db = _dbFactory.Create();
        var entity = await db.Questionnaires.GetItemAsync(1);
        bool isNew = false;

        if (entity is null)
        {
            entity = new Questionnaire { Id = 1 };
            isNew = true;
        }

        bool changed = isNew;

        if (academicUnitId.HasValue && entity.LastAcademicUnitId != academicUnitId.Value)
        {
            entity.LastAcademicUnitId = academicUnitId.Value;
            changed = true;
        }

        if (teacherId.HasValue && entity.LastTeacherId != teacherId.Value)
        {
            entity.LastTeacherId = teacherId.Value;
            changed = true;
        }

        if (!changed) return;

        entity.UpdatedAt = DateTime.UtcNow;

        if (isNew)
            await db.Questionnaires.CreateAsync(entity);

        await db.SaveAsync();
    }

    private static void Apply(QuestionnaireDto dto, Questionnaire entity)
    {
        entity.Role = dto.Role;
        entity.AcademicUnitId = dto.AcademicUnitId;
        entity.TeacherId = dto.TeacherId;
        entity.TravelMinutes = dto.TravelMinutes;
        entity.GetReadyMinutes = dto.GetReadyMinutes;
        entity.ExtraBeforeLessonMinutes = dto.ExtraBeforeLessonMinutes;
        entity.HomeworkIntervalMinutes = dto.HomeworkIntervalMinutes;
        entity.SleepMinutes = dto.SleepMinutes;
        entity.WakeUpTime = dto.WakeUpTime;
        entity.LeaveHomeTime = dto.LeaveHomeTime;
        entity.ArriveUniversityTime = dto.ArriveUniversityTime;
        entity.StartHomeworkTime = dto.StartHomeworkTime;
        entity.UpdatedAt = DateTime.UtcNow;
    }
}
