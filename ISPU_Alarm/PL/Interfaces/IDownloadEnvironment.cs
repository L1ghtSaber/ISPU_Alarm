namespace ISPU_Alarm.PL.Interfaces;

public sealed record DownloadSelection(string Type, bool IsTeacher, string Target);

public interface IDownloadEnvironment
{
    IReadOnlyList<string> ReadTypes();
    void SaveTypes(IReadOnlyList<string> types);
    bool Offline { get; }
    DownloadSelection Restore(bool ownTeacher, string ownTarget);
    void Remember(bool ownTeacher, string ownTarget, DownloadSelection selection);
}
