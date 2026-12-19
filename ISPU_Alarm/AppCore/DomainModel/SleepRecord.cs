namespace ISPU_Alarm.AppCore.DomainModel;

public class SleepRecord
{
    public int Id { get; set; }
    public int? SessionId { get; set; }

    public string SleepDate { get; set; } = "";
    public string? StartedAt { get; set; }
    public string? FinishedAt { get; set; }
    public int DurationMinutes { get; set; }

    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
    public DateTime UpdatedAt { get; set; } = DateTime.UtcNow;
}