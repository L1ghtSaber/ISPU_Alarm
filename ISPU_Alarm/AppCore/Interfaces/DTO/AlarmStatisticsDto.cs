namespace ISPU_Alarm.AppCore.Interfaces.DTO;

public sealed class AlarmStatisticsDto
{
    public int SessionId { get; set; }
    public int Repeats { get; set; }
    public int Attempts { get; set; }
    public int Snoozes { get; set; }
    public long? ElapsedSeconds { get; set; }
}
