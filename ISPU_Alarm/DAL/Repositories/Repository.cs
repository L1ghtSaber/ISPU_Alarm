using ISPU_Alarm.AppCore.Interfaces.Repository;
using Microsoft.EntityFrameworkCore;

namespace ISPU_Alarm.DAL.Repositories;

public class Repository<T> : Repository<T, int>, IRepository<T> where T : class
{
    public Repository(IspuAlarmContext context) : base(context)
    {
    }
}

public class Repository<T, TKey> : IRepository<T, TKey> where T : class where TKey : notnull
{
    protected readonly IspuAlarmContext Context;

    public Repository(IspuAlarmContext context)
    {
        Context = context;
    }

    public virtual async Task<List<T>> GetListAsync()
        => await Context.Set<T>().AsNoTracking().ToListAsync();

    public virtual async Task<T?> GetItemAsync(TKey id)
        => await Context.Set<T>().FindAsync(id);

    public async Task CreateAsync(T item)
        => await Context.Set<T>().AddAsync(item);

    public Task UpdateAsync(T item)
    {
        Context.Set<T>().Update(item);
        return Task.CompletedTask;
    }

    public async Task DeleteAsync(TKey id)
    {
        var item = await Context.Set<T>().FindAsync(id);
        if (item is not null)
            Context.Set<T>().Remove(item);
    }
}
