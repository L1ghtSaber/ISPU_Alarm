using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;

namespace ISPU_Alarm.AppCore.DomainModel;

[Table("questionnaire")]
public class Questionnaire
{
    [Key, Column("id")] public int Id { get; set; }
    [Column("role")] public string? Role { get; set; }

    [Column("academic_unit_id")] public int? AcademicUnitId { get; set; }
    [Column("teacher_id")] public int? TeacherId { get; set; }

    [Column("travel_minutes")] public short? TravelMinutes { get; set; }
    [Column("get_ready_minutes")] public short? GetReadyMinutes { get; set; }
    [Column("extra_before_lesson_minutes")] public short? ExtraBeforeLessonMinutes { get; set; }
    [Column("homework_interval_minutes")] public short? HomeworkIntervalMinutes { get; set; }
    [Column("sleep_minutes")] public short? SleepMinutes { get; set; }

    [Column("wake_up_time")] public TimeSpan? WakeUpTime { get; set; }
    [Column("leave_home_time")] public TimeSpan? LeaveHomeTime { get; set; }
    [Column("arrive_university_time")] public TimeSpan? ArriveUniversityTime { get; set; }
    [Column("start_homework_time")] public TimeSpan? StartHomeworkTime { get; set; }

    [Column("last_academic_unit_id")] public int? LastAcademicUnitId { get; set; }
    [Column("last_teacher_id")] public int? LastTeacherId { get; set; }

    [Column("updated_at")] public DateTime UpdatedAt { get; set; }

    public AcademicUnit? AcademicUnit { get; set; }
    public Teacher? Teacher { get; set; }
    public AcademicUnit? LastAcademicUnit { get; set; }
    public Teacher? LastTeacher { get; set; }
}