using ISPU_Alarm.LayerBusinessLogic.Interfaces;
using ISPU_Alarm.LayerBusinessLogic.Models;
using Microsoft.EntityFrameworkCore;

namespace ISPU_Alarm.LayerDataAccess.Repositories;

public class LessonTypeRepository : ILessonTypeRepository
{
    public async Task<List<LessonType>> GetLessonTypesAsync()
    {
        await using var db = new IspuAlarmContext();
        return await db.LessonTypes.OrderBy(l => l.Id).ToListAsync();
    }
}