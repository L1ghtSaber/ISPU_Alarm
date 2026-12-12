using ISPU_Alarm.AppCore.DomainModel;

namespace ISPU_Alarm.DAL.Repositories;

public class AcademicUnitRepository : Repository<AcademicUnit>
{
    public AcademicUnitRepository(IspuAlarmContext context) : base(context)
    {
    }
}
