using ISPU_Alarm.AppCore.Interfaces.Repository;
using ISPU_Alarm.AppCore.Interfaces.Services;
using ISPU_Alarm.DAL;
using ISPU_Alarm.DAL.ApiClients;
using ISPU_Alarm.DAL.Repositories;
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

        services.AddTransient<IEditorRepository>(_ => new EditorRepository(connectionString));
        services.AddTransient<IEditorService, Services.EditorService>();
        services.AddSingleton<IDbRepositoryFactory, DbRepositoryFactory>();
        services.AddSingleton<IScheduleImporter, ScheduleImporter>();
        services.AddSingleton<IScheduleImportRepository>(_ => new ScheduleImportRepository(connectionString));

        return services;
    }
}
