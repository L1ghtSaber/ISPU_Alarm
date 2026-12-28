using System.Reflection;
using ISPU_Alarm.AppCore.Interfaces.Services;
using ISPU_Alarm.BLL;
using ISPU_Alarm.BLL.Services;
using Microsoft.Data.Sqlite;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Logging;

namespace ISPU_Alarm;

public static class MauiProgram
{
    public static MauiApp CreateMauiApp()
    {
        var asm = Assembly.GetExecutingAssembly();
        using var stream = asm.GetManifestResourceStream("ISPU_Alarm.appsettings.json")
                           ?? throw new InvalidOperationException("Source ISPU_Alarm.appsettings.json not found");

        var cfg = new ConfigurationBuilder().AddJsonStream(stream).Build();
        var conn = cfg.GetConnectionString("DefaultConnection")
                   ?? throw new InvalidOperationException("DefaultConnection string not found");

        var connection = new SqliteConnectionStringBuilder(conn);
        connection.DataSource = Path.Combine(FileSystem.AppDataDirectory, connection.DataSource);
        connection.ForeignKeys = true;
        conn = connection.ToString();

        ServiceCollectionExtensions.InitializeSqliteDb(conn);
        
        var builder = MauiApp.CreateBuilder();
        builder
            .UseMauiApp<App>()
            .ConfigureFonts(fonts =>
            {
                fonts.AddFont("OpenSans-Regular.ttf", "OpenSansRegular");
                fonts.AddFont("OpenSans-Semibold.ttf", "OpenSansSemibold");
            });
        
        builder.Services.AddTransient<IScheduleService, ScheduleService>();
        builder.Services.AddTransient<IScheduleDownloadService, ScheduleDownloadService>();
        builder.Services.AddTransient<IScheduleReferenceService, ScheduleReferenceService>();
        builder.Services.AddTransient<PL.Interfaces.IDownloadEnvironment, PL.Services.DownloadEnvironment>();
        builder.Services.AddTransient<IQuestionnaireService, QuestionnaireService>();
        builder.Services.AddTransient<IEditorService, EditorService>();
        builder.Services.AddTransient<IReportsService, ReportsService>();
        
        builder.Services.AddSqliteDb(conn);
        
        builder.Services.AddTransient<PL.ViewModels.QuestionnaireViewModel>();
        builder.Services.AddTransient<PL.Interfaces.ISchedulePreferences, PL.Services.SchedulePreferences>();
        builder.Services.AddTransient<PL.ViewModels.ScheduleViewModel>();
        builder.Services.AddTransient<AppShell>();

#if DEBUG
        builder.Logging.AddDebug();
#endif

        return builder.Build();
    }
}
