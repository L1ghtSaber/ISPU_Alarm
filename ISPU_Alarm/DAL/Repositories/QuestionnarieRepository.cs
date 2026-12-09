using ISPU_Alarm.AppCore.DomainModel;
using Microsoft.EntityFrameworkCore;

namespace ISPU_Alarm.DAL.Repositories;

public class QuestionnaireRepository : Repository<Questionnaire>
{
    public QuestionnaireRepository(IspuAlarmContext context) : base(context)
    {
    }

    public override async Task<Questionnaire?> GetItemAsync(int id)
    {
        var entity = await base.GetItemAsync(id);
        if (entity is not null && Context.Entry(entity).State == EntityState.Unchanged)
        {
            await Context.Entry(entity).ReloadAsync();
            if (Context.Entry(entity).State == EntityState.Detached) return null;
        }
        return entity;
    }
}
