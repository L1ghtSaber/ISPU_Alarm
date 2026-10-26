using ISPU_Alarm.LayerBusinessLogic.Interfaces;
using ISPU_Alarm.LayerBusinessLogic.Models;
using Microsoft.EntityFrameworkCore;

namespace ISPU_Alarm.LayerDataAccess.Repositories;

public class TeacherRepository : ITeacherRepository
{
    public async Task<List<Teacher>> GetTeachersAsync()
    {
        await using var db = new IspuAlarmContext();
        return await db.Teachers.OrderBy(t => t.Name).ToListAsync();
    }
}