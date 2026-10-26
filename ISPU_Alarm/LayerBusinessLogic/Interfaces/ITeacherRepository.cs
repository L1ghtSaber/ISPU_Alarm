using ISPU_Alarm.LayerBusinessLogic.Models;

namespace ISPU_Alarm.LayerBusinessLogic.Interfaces;

public interface ITeacherRepository
{
    Task<List<Teacher>> GetTeachersAsync();
}