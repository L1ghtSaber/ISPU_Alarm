namespace ISPU_Alarm.AppCore.Interfaces.DTO;

public class LessonDto
{
    public int Id { get; set; }
    public short TimeslotId { get; set; }
    public short WeekDayId { get; set; }
    public short WeekNumber { get; set; }
    public short? LessonTypeId { get; set; }
    public int? SubjectId { get; set; }
    public string? Note { get; set; }
    public IReadOnlyList<int> AcademicUnitIds { get; set; } = [];
    public IReadOnlyList<int> TeacherIds { get; set; } = [];
    public IReadOnlyList<int> ClassroomIds { get; set; } = [];
    public int? SemesterId { get; set; }
    public int? ScheduleTypeId { get; set; }
    public DateOnly? OccurrenceDate { get; set; }
    public string Source { get; set; } = "";
    public bool IsPartial { get; set; }
}
