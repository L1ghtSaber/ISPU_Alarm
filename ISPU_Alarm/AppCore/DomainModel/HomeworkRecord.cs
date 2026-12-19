namespace ISPU_Alarm.AppCore.DomainModel;

public class HomeworkRecord
{
    public int Id { get; set; }
    public int? SessionId { get; set; }

    public string HomeworkDate { get; set; } = "";
    public string? StartedAt { get; set; }
    public string? FinishedAt { get; set; }
    public int DurationMinutes { get; set; }

    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
    public DateTime UpdatedAt { get; set; } = DateTime.UtcNow;
}