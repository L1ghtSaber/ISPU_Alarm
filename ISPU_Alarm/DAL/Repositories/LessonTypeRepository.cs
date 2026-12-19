using ISPU_Alarm.AppCore.DomainModel;

namespace ISPU_Alarm.DAL.Repositories;

public class LessonTypeRepository : Repository<LessonType, short>
{
    public LessonTypeRepository(IspuAlarmContext context) : base(context)
    {
    }
}
