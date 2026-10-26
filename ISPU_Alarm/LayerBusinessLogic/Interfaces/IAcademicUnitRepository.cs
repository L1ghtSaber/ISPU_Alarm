using ISPU_Alarm.LayerBusinessLogic.Models;

namespace ISPU_Alarm.LayerBusinessLogic.Interfaces;

public interface IAcademicUnitRepository
{
    Task<List<AcademicUnit>> GetAcademicUnitsAsync();
}