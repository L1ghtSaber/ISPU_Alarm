using ApplicationCore.Interfaces.Repository;
using DAL;
using Ninject.Modules;

// todo [[[[[[[удалить после лабы]]]]]]]

namespace ISPU_Alarm.Util;

public class RepositoryModule : NinjectModule
{
    private readonly string _connectionString;

    public RepositoryModule(string connectionString)
    {
        _connectionString = connectionString;
    }

    public override void Load()
    {
        Bind<IDbRepository>()
            .To<DbRepository>()
            .InTransientScope()
            .WithConstructorArgument("connectionString", _connectionString);
    }
}