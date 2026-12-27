namespace ISPU_Alarm.AppCore.Interfaces.Errors;

public class AppErrorException : Exception
{
    public AppError Error { get; }

    public AppErrorException(AppErrorCode code, params object?[] parameters)
        : base(code.ToString())
    {
        Error = new(code, parameters);
    }
}

public sealed class AppInputException(AppErrorCode code, params object?[] parameters)
    : AppErrorException(code, parameters) { }

public sealed class SourceDataException(AppErrorCode code, params object?[] parameters)
    : AppErrorException(code, parameters) { }
