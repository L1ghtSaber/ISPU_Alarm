using ISPU_Alarm.LayerBusinessLogic.Interfaces;
using ISPU_Alarm.LayerBusinessLogic.Models;
using Microsoft.EntityFrameworkCore;

namespace ISPU_Alarm.LayerDataAccess.Repositories;

public class WeekDayRepository : IWeekDayRepository
{
    public async Task<List<WeekDay>> GetWeekDaysAsync()
    {
        await using var db = new IspuAlarmContext();
        return await db.WeekDays.OrderBy(w => w.Id).ToListAsync();
    }
}