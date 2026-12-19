using Microsoft.EntityFrameworkCore;
using ISPU_Alarm.AppCore.DomainModel;

namespace ISPU_Alarm.DAL.Repositories;

public class UserEventRepository : Repository<UserEvent>
{
    public UserEventRepository(IspuAlarmContext context) : base(context)
    {
    }

    private IQueryable<UserEvent> WithCalendar()
        => Context.UserEvents.Include(e => e.Timing)
            .Include(e => e.Pauses).Include(e => e.Exceptions).AsSplitQuery();

    public override Task<List<UserEvent>> GetListAsync()
        => WithCalendar().AsNoTracking().ToListAsync();

    public override Task<UserEvent?> GetItemAsync(int id)
        => WithCalendar()
            .SingleOrDefaultAsync(e => e.Id == id);
}
