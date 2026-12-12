using ISPU_Alarm.AppCore.DomainModel;

namespace ISPU_Alarm.DAL.Repositories;

public class SubjectRepository : Repository<Subject>
{
    public SubjectRepository(IspuAlarmContext context) : base(context)
    {
    }
}
