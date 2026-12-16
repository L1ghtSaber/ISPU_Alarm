using ISPU_Alarm.AppCore.Interfaces.Repository;
using ISPU_Alarm.AppCore.Interfaces.Services;
using ISPU_Alarm.DAL;
using ISPU_Alarm.DAL.ApiClients;
using Microsoft.EntityFrameworkCore;

namespace ISPU_Alarm.BLL;

public static class ServiceCollectionExtensions
{
    public static void InitializeSqliteDb(
        string connectionString)
    {
        DatabaseInitializer.Initialize(connectionString);
    }
    public static IServiceCollection AddSqliteDb(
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
