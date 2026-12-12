namespace ISPU_Alarm.AppCore.DomainModel;

public class Lesson
{
    public int Id { get; set; }
    public short? TimeslotId { get; set; }
    public short? WeekDayId { get; set; }
    public short? WeekNumber { get; set; }
    public short? LessonTypeId { get; set; }
    public int? AcademicUnitId { get; set; }
    public int? SubjectId { get; set; }
    
    public string? Note { get; set; }

    public UserEvent? UserEvent { get; set; }
    public Timeslot? Timeslot { get; set; }
    public WeekDay? WeekDay { get; set; }
    public LessonType? LessonType { get; set; }
    public ICollection<Classroom> Classrooms { get; set; } = new List<Classroom>();
    public AcademicUnit? AcademicUnit { get; set; }
    public ICollection<Teacher> Teachers { get; set; } = new List<Teacher>();
    public Subject? Subject { get; set; }
}
