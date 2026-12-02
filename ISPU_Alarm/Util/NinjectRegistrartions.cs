using ApplicationCore.Interfaces.Services;
using BLL.Services;
using Ninject.Modules;

namespace ISPU_Alarm.Util;

// todo [[[[[[[удалить после лабы]]]]]]]
public class NinjectRegistrations : NinjectModule
{
    public override void Load()
    {
        Bind<IScheduleService>().To<ScheduleService>().InTransientScope();
        Bind<IQuestionnaireService>().To<QuestionnaireService>().InTransientScope();
        Bind<IReportsService>().To<ReportsService>().InTransientScope();
    }
}