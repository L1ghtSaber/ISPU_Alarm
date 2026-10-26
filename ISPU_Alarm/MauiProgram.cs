using ISPU_Alarm.LayerBusinessLogic.Interfaces;
using ISPU_Alarm.LayerBusinessLogic.Services;
using ISPU_Alarm.LayerDataAccess.Repositories;
using Microsoft.Extensions.Logging;

namespace ISPU_Alarm;

public static class MauiProgram
{
    public static IServiceProvider Services { get; private set; } = null!;
    
    public static MauiApp CreateMauiApp()
    {
        var builder = MauiApp.CreateBuilder();
        builder
            .UseMauiApp<App>()
            .ConfigureFonts(fonts =>
            {
                fonts.AddFont("OpenSans-Regular.ttf", "OpenSansRegular");
                fonts.AddFont("OpenSans-Semibold.ttf", "OpenSansSemibold");
            });
        
        // регистрация времени жизни
        // transient - новый экземпляр при каждом запросе
        builder.Services.AddTransient<ILessonRepository, LessonRepository>();
        builder.Services.AddTransient<ISubjectRepository, SubjectRepository>();
        builder.Services.AddTransient<ITeacherRepository, TeacherRepository>();
        builder.Services.AddTransient<IClassroomRepository, ClassroomRepository>();
        builder.Services.AddTransient<ILessonTypeRepository, LessonTypeRepository>();
        builder.Services.AddTransient<IWeekDayRepository, WeekDayRepository>();
        builder.Services.AddTransient<ITimeslotRepository, TimeslotRepository>();
        builder.Services.AddTransient<IAcademicUnitRepository, AcademicUnitRepository>();
        builder.Services.AddTransient<IUserEventRepository, UserEventRepository>();
        
        builder.Services.AddTransient<ScheduleService>();
#if DEBUG
        builder.Logging.AddDebug();
#endif

        var app = builder.Build();
        Services = app.Services;
        return app;
    }
}