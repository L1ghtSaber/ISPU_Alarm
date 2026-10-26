using ISPU_Alarm.LayerBusinessLogic.Models;

namespace ISPU_Alarm.LayerBusinessLogic.Interfaces;

public interface ILessonTypeRepository
{
    Task<List<LessonType>> GetLessonTypesAsync();
}