namespace ISPU_Alarm.AppCore.Interfaces.DTO;

public sealed class ScheduleHistoryDto
{
    public int Id { get; set; }
    public int? SemesterId { get; set; }
    public string? ScheduleType { get; set; }
    public string? Target { get; set; }
    public string? Role { get; set; }
    public DateTime FetchedAt { get; set; }
    public string Status { get; set; } = "";
    public int PageCount { get; set; }
    public string? Error { get; set; }
}
