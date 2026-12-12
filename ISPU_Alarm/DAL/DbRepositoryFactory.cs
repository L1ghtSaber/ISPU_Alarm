using ISPU_Alarm.AppCore.Interfaces.Repository;
using Microsoft.EntityFrameworkCore;

namespace ISPU_Alarm.DAL;

public class DbRepositoryFactory : IDbRepositoryFactory
{
    private readonly IDbContextFactory<IspuAlarmContext> _factory;

    public DbRepositoryFactory(IDbContextFactory<IspuAlarmContext> factory)
    {
        _factory = factory;
    }

    public IDbRepository Create()
        => new DbRepository(_factory.CreateDbContext());
}
