using ISPU_Alarm.LayerBusinessLogic.Models;

namespace ISPU_Alarm.LayerBusinessLogic.Interfaces;

public interface ISubjectRepository
{
    Task<List<Subject>> GetSubjectsAsync();
}