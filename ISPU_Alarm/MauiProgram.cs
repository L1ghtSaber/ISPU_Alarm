using System.Reflection;
using ISPU_Alarm.Util;
using BLL.Util;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Logging;
using Ninject;

namespace ISPU_Alarm;

public static class MauiProgram
{
    public static IKernel Kernel { get; private set; } = null!;

    public static MauiApp CreateMauiApp()
    {
        var asm = Assembly.GetExecutingAssembly();
        using var stream = asm.GetManifestResourceStream("ISPU_Alarm.appsettings.json")
                           ?? throw new InvalidOperationException("Source ISPU_Alarm.appsettings.json not found");

        var cfg = new ConfigurationBuilder().AddJsonStream(stream).Build();
        var conn = cfg.GetConnectionString("DefaultConnection")
                   ?? throw new InvalidOperationException("DefaultConnection string not found");

        Kernel = new StandardKernel(new NinjectRegistrations(), new RepositoryModule(conn));

        var builder = MauiApp.CreateBuilder();
        builder
            .UseMauiApp<App>()
            .ConfigureFonts(fonts =>
            {
                fonts.AddFont("OpenSans-Regular.ttf", "OpenSansRegular");
                fonts.AddFont("OpenSans-Semibold.ttf", "OpenSansSemibold");
            });

#if DEBUG
        builder.Logging.AddDebug();
#endif

        return builder.Build();
    }
}