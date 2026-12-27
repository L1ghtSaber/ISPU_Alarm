namespace ISPU_Alarm.AppCore.Interfaces.DTO;

public class HomeworkRecordDto
{
    public int Id { get; set; }
    public DateOnly Day { get; set; }
    public DateTime? StartedAt { get; set; }
    public DateTime? FinishedAt { get; set; }
    public int DurationMinutes { get; set; }
    public int? SessionId { get; set; }
}
