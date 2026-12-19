namespace ISPU_Alarm.AppCore.DomainModel;

public class AlarmSession
{
    public int Id { get; set; }
    public int? AlarmId { get; set; }
    public string AlarmTitle { get; set; } = "";
    public string ScheduledAt { get; set; } = "";
    public string? FirstFiredAt { get; set; }
    public string? FinishedAt { get; set; }
    public string Outcome { get; set; } = "pending";
}
