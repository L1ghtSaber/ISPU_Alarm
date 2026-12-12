using ISPU_Alarm.AppCore.Interfaces.DTO;

namespace ISPU_Alarm.AppCore.Interfaces.Services;

public interface IQuestionnaireService
{
    Task<QuestionnaireDto> GetAsync();
    Task SaveAsync(QuestionnaireDto dto);
    Task UpdateLastScheduleViewAsync(int? academicUnitId, int? teacherId);
}
