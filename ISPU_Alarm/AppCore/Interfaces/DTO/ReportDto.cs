namespace ISPU_Alarm.AppCore.Interfaces.DTO;

public class ReportDto
{
    public string? Role { get; set; }
    public string? TargetDisplay { get; set; }

    public short? SleepMinutes { get; set; }
    public short? TravelMinutes { get; set; }
    public short? GetReadyMinutes { get; set; }
    public short? ExtraBeforeLessonMinutes { get; set; }

    public int TotalLessons { get; set; }
    public double AverageLessonsPerDay { get; set; }

    public string? BusiestDayName { get; set; }
    public int BusiestDayLessons { get; set; }

    public int FreeMinutesPerDay { get; set; }

    public List<DayLoadDto> DaysLoad { get; set; } = new();

    public double? SleepHours => SleepMinutes.HasValue ? SleepMinutes.Value / 60.0 : null;
}
