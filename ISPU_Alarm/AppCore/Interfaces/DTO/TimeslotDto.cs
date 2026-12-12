namespace ISPU_Alarm.AppCore.Interfaces.DTO;

public class TimeslotDto
{
    public short Id { get; set; }
    public TimeSpan StartTime { get; set; }
    public TimeSpan EndTime { get; set; }
}
