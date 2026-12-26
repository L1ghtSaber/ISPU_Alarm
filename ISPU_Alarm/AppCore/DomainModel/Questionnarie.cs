namespace ISPU_Alarm.AppCore.DomainModel;

public class Questionnaire
{
    public int Id { get; set; }
    public string? Gender { get; set; }
    public string Role { get; set; } = "";

    public int? AcademicUnitId { get; set; }
    public int? TeacherId { get; set; }

    public short? TravelMinutes { get; set; }
    public short? GetReadyMinutes { get; set; }
    public short? ExtraBeforeLessonMinutes { get; set; }
    public short? HomeworkIntervalMinutes { get; set; }
    public short? SleepMinutes { get; set; }

    public TimeSpan? WakeUpTime { get; set; }
    public TimeSpan? LeaveHomeTime => Shift(WakeUpTime, GetReadyMinutes);
    public TimeSpan? ArriveUniversityTime => Shift(LeaveHomeTime, TravelMinutes);
    public TimeSpan? StartHomeworkTime { get; set; }
    public TimeSpan? BedTime => Shift(WakeUpTime, -SleepMinutes);

    public DateTime UpdatedAt { get; set; }
    public AcademicUnit? AcademicUnit { get; set; }
    public Teacher? Teacher { get; set; }

    private static TimeSpan? Shift(TimeSpan? time, int? minutes)
        => time.HasValue && minutes.HasValue
            ? Helpers.QuestionnaireTime.Shift(time.Value, minutes.Value) : null;
}
