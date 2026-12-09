using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;

namespace ISPU_Alarm.AppCore.DomainModel;

[Table("lesson")]
public class Lesson
{
    [Key, Column("id")] public int Id { get; set; }
    [Column("timeslot_id")] public short? TimeslotId { get; set; }
    [Column("week_day_id")] public short? WeekDayId { get; set; }
    [Column("week_number")] public short? WeekNumber { get; set; }
    [Column("lesson_type_id")] public short? LessonTypeId { get; set; }
    [Column("academic_unit_id")] public int? AcademicUnitId { get; set; }
    [Column("subject_id")] public int? SubjectId { get; set; }
    
    [Column("note")] public string? Note { get; set; }

    public UserEvent? UserEvent { get; set; }
    public Timeslot? Timeslot { get; set; }
    public WeekDay? WeekDay { get; set; }
    public LessonType? LessonType { get; set; }
    public ICollection<Classroom> Classrooms { get; set; } = new List<Classroom>();
    public AcademicUnit? AcademicUnit { get; set; }
    public ICollection<Teacher> Teachers { get; set; } = new List<Teacher>();
    public Subject? Subject { get; set; }
}
