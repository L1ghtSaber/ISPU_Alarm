namespace ISPU_Alarm.AppCore.Interfaces.Services;

public interface IScheduleImporter
{
    Task<string> LoadAsync(IProgress<string> progress);
}
