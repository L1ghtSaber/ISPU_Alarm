namespace ISPU_Alarm.AppCore.Interfaces.DTO;

public class DayLoadDto
{
    public short WeekDayId { get; set; }
    public string? WeekDayName { get; set; }
    public int LessonCount { get; set; }
    public int BusyMinutes { get; set; }
}
