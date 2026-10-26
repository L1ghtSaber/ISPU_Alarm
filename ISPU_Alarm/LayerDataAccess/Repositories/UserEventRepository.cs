using ISPU_Alarm.LayerBusinessLogic.Interfaces;
using ISPU_Alarm.LayerBusinessLogic.Models;

namespace ISPU_Alarm.LayerDataAccess.Repositories;

public class UserEventRepository : IUserEventRepository
{
    public async Task<UserEvent> AddAsync(UserEvent userEvent)
    {
        await using var db = new IspuAlarmContext();
        db.UserEvents.Add(userEvent);
        await db.SaveChangesAsync();
        return userEvent;
    }

    public async Task DeleteAsync(int id)
    {
        await using var db = new IspuAlarmContext();
        var ue = await db.UserEvents.FindAsync(id);
        if (ue is null) return;
        db.UserEvents.Remove(ue);
        await db.SaveChangesAsync();
    }

    public async Task<UserEvent?> FindAsync(int id)
    {
        await using var db = new IspuAlarmContext();
        return await db.UserEvents.FindAsync(id);
    }
}