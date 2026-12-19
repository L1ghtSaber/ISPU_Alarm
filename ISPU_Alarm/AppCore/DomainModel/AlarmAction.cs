namespace ISPU_Alarm.AppCore.DomainModel;

public class AlarmAction
{
    public int Id { get; set; }
    public int SessionId { get; set; }
    public int SequenceNo { get; set; }
    public string Action { get; set; } = "";
    public string? StartedAt { get; set; }
    public string OccurredAt { get; set; } = "";
    public string? Result { get; set; }
}
