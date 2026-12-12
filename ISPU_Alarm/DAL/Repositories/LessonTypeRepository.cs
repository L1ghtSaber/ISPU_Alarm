using ISPU_Alarm.AppCore.DomainModel;

namespace ISPU_Alarm.DAL.Repositories;

public class LessonTypeRepository : Repository<LessonType>
{
    public LessonTypeRepository(IspuAlarmContext context) : base(context)
    {
    }
}
