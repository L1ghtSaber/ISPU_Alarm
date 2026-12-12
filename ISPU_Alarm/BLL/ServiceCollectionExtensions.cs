using ISPU_Alarm.AppCore.Interfaces.Services;
using ISPU_Alarm.BLL.Services;
using Microsoft.Extensions.DependencyInjection;

namespace ISPU_Alarm.BLL;

public static class ServiceCollectionExtensions
{
    public static IServiceCollection AddBLL(this IServiceCollection services)
    {
        services.AddTransient<IScheduleService, ScheduleService>();
        services.AddTransient<IQuestionnaireService, QuestionnaireService>();
        services.AddTransient<IReportsService, ReportsService>();
        return services;
    }
}
