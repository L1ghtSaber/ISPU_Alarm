using ISPU_Alarm.AppCore.Enums;

namespace ISPU_Alarm.AppCore.Interfaces.DTO;

public class LessonDto
{
    public int Id { get; set; }
    public int? SemesterId { get; set; }
    public string? ScheduleType { get; set; }
    public short? TimeslotId { get; set; }
    public short? WeekDayId { get; set; }
    public short? WeekNumber { get; set; }
    public short? LessonTypeId { get; set; }
    public List<int> ClassroomIds { get; set; } = new();
    public List<int> AcademicUnitIds { get; set; } = new();
    public List<int> TeacherIds { get; set; } = new();
    public int? SubjectId { get; set; }

    public string? Note { get; set; }
    
    public string? SubjectName { get; set; }
    public string? TeacherName { get; set; }
    public string? ClassroomName { get; set; }
    public string? LessonTypeName { get; set; }
    public NormLessonType NormalizedType { get; set; } = NormLessonType.OTHER;
    public string? AcademicUnitDisplay { get; set; }
}
