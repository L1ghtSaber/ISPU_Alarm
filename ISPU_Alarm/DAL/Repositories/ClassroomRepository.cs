using ISPU_Alarm.AppCore.DomainModel;

namespace ISPU_Alarm.DAL.Repositories;

public class ClassroomRepository : Repository<Classroom>
{
    public ClassroomRepository(IspuAlarmContext context) : base(context)
    {
    }
}
