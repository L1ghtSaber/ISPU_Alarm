namespace ISPU_Alarm.AppCore.DomainModel;

public class Questionnaire
{
    public int Id { get; set; }
    public string? Role { get; set; }

    public int? AcademicUnitId { get; set; }
    public int? TeacherId { get; set; }

    public short? TravelMinutes { get; set; }
    public short? GetReadyMinutes { get; set; }
    public short? ExtraBeforeLessonMinutes { get; set; }
    public short? HomeworkIntervalMinutes { get; set; }
    public short? SleepMinutes { get; set; }

    public TimeSpan? WakeUpTime { get; set; }
    public TimeSpan? LeaveHomeTime { get; set; }
    public TimeSpan? ArriveUniversityTime { get; set; }
    public TimeSpan? StartHomeworkTime { get; set; }
    public TimeSpan? BedTime { get; set; }

    public int? LastAcademicUnitId { get; set; }
    public int? LastTeacherId { get; set; }

    public DateTime UpdatedAt { get; set; }

    public AcademicUnit? AcademicUnit { get; set; }
    public Teacher? Teacher { get; set; }
    public AcademicUnit? LastAcademicUnit { get; set; }
    public Teacher? LastTeacher { get; set; }
}
