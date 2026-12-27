namespace ISPU_Alarm.AppCore.Interfaces.DTO;

public class EventPauseDto
{
    public int? EventId { get; set; }
    public DateOnly FromDate { get; set; }
    public DateOnly ThroughDate { get; set; }
}
