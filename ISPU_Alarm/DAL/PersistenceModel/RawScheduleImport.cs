namespace ISPU_Alarm.DAL.PersistenceModel;

internal sealed class RawScheduleImport
{
    public int? StudyYear { get; set; }
    public int Id { get; set; }
    public string SourceUrl { get; set; } = "";
    public int? SemesterId { get; set; }
    public int? ScheduleTypeId { get; set; }
    public string? RequestedRole { get; set; }
    public string? Target { get; set; }
    public DateTime FetchedAt { get; set; } = DateTime.UtcNow;
    public string Status { get; set; } = "";
    public string ParserVersion { get; set; } = "";
    public bool AcceptedPartial { get; set; }
    public string? Error { get; set; }
}
