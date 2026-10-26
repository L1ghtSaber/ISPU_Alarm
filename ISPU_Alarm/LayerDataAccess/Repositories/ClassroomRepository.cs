using ISPU_Alarm.LayerBusinessLogic.Interfaces;
using ISPU_Alarm.LayerBusinessLogic.Models;
using Microsoft.EntityFrameworkCore;

namespace ISPU_Alarm.LayerDataAccess.Repositories;

public class ClassroomRepository : IClassroomRepository
{
    public async Task<List<Classroom>> GetClassroomsAsync()
    {
        await using var db = new IspuAlarmContext();
        return await db.Classrooms.OrderBy(c => c.Name).ToListAsync();
    }
}