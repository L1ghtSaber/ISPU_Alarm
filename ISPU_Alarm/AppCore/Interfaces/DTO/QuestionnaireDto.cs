namespace ISPU_Alarm.AppCore.Interfaces.DTO;

public class QuestionnaireDto
{
    public int Id { get; set; } = 1;
    public string? Role { get; set; }
    public bool IsSaved { get; set; }
    public string? TargetText { get; set; }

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

    public bool IsStudent => Role == "student";
    public bool IsTeacher => Role == "teacher";
}
