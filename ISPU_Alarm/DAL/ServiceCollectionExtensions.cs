using ISPU_Alarm.AppCore.Interfaces.Repository;
using ISPU_Alarm.AppCore.Interfaces.Services;
using ISPU_Alarm.DAL.ApiClients;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace ISPU_Alarm.DAL;

public static class ServiceCollectionExtensions
{
    public static IServiceCollection AddDAL(
        this IServiceCollection services,
        string connectionString)
    {
        services.AddDbContextFactory<IspuAlarmContext>(
            opt => opt.UseSqlite(connectionString));

        services.AddSingleton<IDbRepositoryFactory, DbRepositoryFactory>();
        services.AddSingleton<IScheduleImporter>(_ => new ScheduleImporter(connectionString));

        return services;
    }
}
