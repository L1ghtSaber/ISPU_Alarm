using System.Reflection;
using ISPU_Alarm.DAL;
using ISPU_Alarm.BLL;
using ISPU_Alarm.PL.Views;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Data.Sqlite;
using Microsoft.Maui.Storage;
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

        DatabaseInitializer.Initialize(conn);

        var builder = MauiApp.CreateBuilder();
        builder
            .UseMauiApp<App>()
            .ConfigureFonts(fonts =>
            {
                fonts.AddFont("OpenSans-Regular.ttf", "OpenSansRegular");
                fonts.AddFont("OpenSans-Semibold.ttf", "OpenSansSemibold");
            });

        builder.Services.AddDAL(conn);
        builder.Services.AddSingleton(new ISPU_Alarm.DAL.ApiClients.ScheduleImporter(conn));
        builder.Services.AddBLL();
        builder.Services.AddTransient<MainPage>();

#if DEBUG
        builder.Logging.AddDebug();
#endif

        return builder.Build();
    }
}
