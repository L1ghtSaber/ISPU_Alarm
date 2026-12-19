namespace ISPU_Alarm.AppCore.DomainModel;

public class AllGameRecord
{
    public int Id { get; set; }
    public int GameId { get; set; }
    public string StartedAt { get; set; } = "";
    public string? FinishedAt { get; set; }
    public long? Score { get; set; }
    public string Outcome { get; set; } = "running";
}
