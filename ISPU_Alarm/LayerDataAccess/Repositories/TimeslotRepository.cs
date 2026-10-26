using ISPU_Alarm.LayerBusinessLogic.Interfaces;
using ISPU_Alarm.LayerBusinessLogic.Models;
using Microsoft.EntityFrameworkCore;

namespace ISPU_Alarm.LayerDataAccess.Repositories;

public class TimeslotRepository : ITimeslotRepository
{
    public async Task<List<Timeslot>> GetTimeslotsAsync()
    {
        await using var db = new IspuAlarmContext();
        return await db.Timeslots.OrderBy(t => t.Id).ToListAsync();
    }
}