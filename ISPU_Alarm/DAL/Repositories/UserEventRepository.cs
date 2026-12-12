using ISPU_Alarm.AppCore.DomainModel;

namespace ISPU_Alarm.DAL.Repositories;

public class UserEventRepository : Repository<UserEvent>
{
    public UserEventRepository(IspuAlarmContext context) : base(context)
    {
    }
}
