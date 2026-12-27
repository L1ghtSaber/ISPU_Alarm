namespace ISPU_Alarm.AppCore.Interfaces.DTO;

public class EventExceptionDto
{
    public int EventId { get; set; }
    public DateTime OriginalStart { get; set; }
    public int? ReplacementEventId { get; set; }
}
