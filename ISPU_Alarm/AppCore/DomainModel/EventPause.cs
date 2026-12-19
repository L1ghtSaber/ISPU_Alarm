namespace ISPU_Alarm.AppCore.DomainModel;

public class EventPause
{
    public int Id { get; set; }
    public string Scope { get; set; } = "";
    public int? EventId { get; set; }
    public string FromDate { get; set; } = "";
    public string ThroughDate { get; set; } = "";
}
