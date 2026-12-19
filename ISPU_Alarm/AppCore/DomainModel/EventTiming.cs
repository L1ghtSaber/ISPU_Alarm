namespace ISPU_Alarm.AppCore.DomainModel;

public class EventTiming
{
    public int EventId { get; set; }
    public string TimeZone { get; set; } = "local";
    public bool IsRecurring { get; set; }
    public string? OneTimeStart { get; set; }
    public string? OneTimeEnd { get; set; }
    public string? RecFrequency { get; set; }
    public int? RecInterval { get; set; }
    public string? RecStartDate { get; set; }
    public string? RecUntilDate { get; set; }
    public int? DaysOfWeek { get; set; }
    public int? RecStartTime { get; set; }
    public int? RecEndTime { get; set; }
    public int? EndDayOffset { get; set; }
}
