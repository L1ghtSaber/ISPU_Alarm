using ISPU_Alarm.LayerBusinessLogic.Interfaces;
using ISPU_Alarm.LayerBusinessLogic.Models;
using Microsoft.EntityFrameworkCore;

namespace ISPU_Alarm.LayerDataAccess.Repositories;

public class AcademicUnitRepository : IAcademicUnitRepository
{
    public async Task<List<AcademicUnit>> GetAcademicUnitsAsync()
    {
        await using var db = new IspuAlarmContext();
        return await db.AcademicUnits.OrderBy(a => a.FullName).ToListAsync();
    }
}