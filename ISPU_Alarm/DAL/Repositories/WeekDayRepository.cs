using ISPU_Alarm.AppCore.DomainModel;

namespace ISPU_Alarm.DAL.Repositories;

public class WeekDayRepository : Repository<WeekDay, short>
{
    public WeekDayRepository(IspuAlarmContext context) : base(context)
    {
    }
}
