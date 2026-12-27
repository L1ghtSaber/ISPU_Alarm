namespace ISPU_Alarm.AppCore.Interfaces.DTO;

public class EventTimingDto
{
    public int EventId { get; set; }
    public DateTime? OneTimeStart { get; set; }
    public DateTime? OneTimeEnd { get; set; }
    public string? Frequency { get; set; }
    public int? Interval { get; set; }
    public DateOnly? StartDate { get; set; }
    public DateOnly? UntilDate { get; set; }
    public int? DaysOfWeek { get; set; }
    public int? StartMinutes { get; set; }
    public int? EndMinutes { get; set; }
    public int? EndDayOffset { get; set; }
    public string TimeZone { get; set; } = "local";
}
