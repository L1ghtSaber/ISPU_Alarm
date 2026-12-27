namespace ISPU_Alarm.AppCore.Interfaces.Errors;

public sealed class AppError
{
    public AppErrorCode Code { get; }
    public IReadOnlyList<object?> Parameters { get; }

    public AppError(AppErrorCode code, params object?[] parameters)
    {
        Code = code;
        Parameters = Array.AsReadOnly(parameters);
    }
}

public enum ScheduleSiteField
{
    TYPE,
    ROLE,
    FACULTY,
    COURSE,
    OBJECT,
    SUBGROUP,
    OTHER
}
