using ISPU_Alarm.LayerBusinessLogic.Interfaces;
using ISPU_Alarm.LayerBusinessLogic.Models;
using Microsoft.EntityFrameworkCore;

namespace ISPU_Alarm.LayerDataAccess.Repositories;

public class SubjectRepository : ISubjectRepository
{
    public async Task<List<Subject>> GetSubjectsAsync()
    {
        await using var db = new IspuAlarmContext();
        return await db.Subjects.OrderBy(s => s.Name).ToListAsync();
    }
}