using ISPU_Alarm.AppCore.Interfaces.Repository;
using Microsoft.EntityFrameworkCore;

namespace ISPU_Alarm.DAL.Repositories;

public class Repository<T> : IRepository<T> where T : class
{
    protected readonly IspuAlarmContext Context;

    public Repository(IspuAlarmContext context)
    {
        Context = context;
    }

    public async Task<List<T>> GetListAsync()
        => await Context.Set<T>().AsNoTracking().ToListAsync();

    public virtual async Task<T?> GetItemAsync(int id)
        => await Context.Set<T>().FindAsync(id);

    public async Task CreateAsync(T item)
        => await Context.Set<T>().AddAsync(item);

    public Task UpdateAsync(T item)
    {
        Context.Set<T>().Update(item);
        return Task.CompletedTask;
    }

    public async Task DeleteAsync(int id)
    {
        var item = await Context.Set<T>().FindAsync(id);
        if (item is not null)
            Context.Set<T>().Remove(item);
    }
}
