using ISPU_Alarm.AppCore.DomainModel;

namespace ISPU_Alarm.DAL.Repositories;

public class TimeslotRepository : Repository<Timeslot>
{
    public TimeslotRepository(IspuAlarmContext context) : base(context)
    {
    }
}
