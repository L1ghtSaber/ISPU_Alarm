using ISPU_Alarm.AppCore.DomainModel;

namespace ISPU_Alarm.DAL.Repositories;

public class TeacherRepository : Repository<Teacher>
{
    public TeacherRepository(IspuAlarmContext context) : base(context)
    {
    }
}
