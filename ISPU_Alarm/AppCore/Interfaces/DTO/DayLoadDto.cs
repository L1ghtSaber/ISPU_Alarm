namespace ISPU_Alarm.AppCore.Interfaces.DTO;

public class DayLoadDto
{
    public DateOnly Date { get; set; }
    public double PersonalMinutes { get; set; }
    public double FreeMinutes { get; set; }
    public short WeekDayId { get; set; }
    public string? WeekDayName { get; set; }
    public int LessonCount { get; set; }
    public int BusyMinutes { get; set; }
}
