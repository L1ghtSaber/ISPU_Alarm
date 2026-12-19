namespace ISPU_Alarm.AppCore.DomainModel;

public class EventException
{
    public int EventId { get; set; }
    public string OriginalStart { get; set; } = "";
    public string Action { get; set; } = "";
    public int? ReplacementEventId { get; set; }
}
