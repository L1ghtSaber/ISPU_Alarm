using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;

namespace ISPU_Alarm.Models;

// аннотации метаданных (сопоставление имён таблиц и полей)
[Table("subject")]
public class Subject
{
    [Key, Column("id")] public int Id { get; set; } // ключ
    [Column("name")] public string Name { get; set; } = "";

    public ICollection<Lesson> Lessons { get; set; } = new List<Lesson>(); // связь с таблицей занятий
}

[Table("timeslot")]
public class Timeslot
{
    [Key, Column("id")] public short Id { get; set; }
    [Column("start_time")] public TimeSpan StartTime { get; set; }
    [Column("end_time")] public TimeSpan EndTime { get; set; }

    public ICollection<Lesson> Lessons { get; set; } = new List<Lesson>();
}

[Table("classroom")]
public class Classroom
{
    [Key, Column("id")] public int Id { get; set; }
    [Column("name")] public string Name { get; set; } = "";

    public ICollection<Lesson> Lessons { get; set; } = new List<Lesson>();
}

[Table("weekday")]
public class WeekDay
{
    [Key, Column("id")] public short Id { get; set; }
    [Column("short_name")] public string ShortName { get; set; } = "";
    [Column("name")] public string Name { get; set; } = "";

    public ICollection<Lesson> Lessons { get; set; } = new List<Lesson>();
}

[Table("teacher")]
public class Teacher
{
    [Key, Column("id")] public int Id { get; set; }
    [Column("name")] public string? Name { get; set; }

    public ICollection<Lesson> Lessons { get; set; } = new List<Lesson>();
}

[Table("academicunit")]
public class AcademicUnit
{
    [Key, Column("id")] public int Id { get; set; }
    [Column("study_year")] public short? StudyYear { get; set; }
    [Column("number")] public short? Number { get; set; }
    [Column("name")] public string? Name { get; set; }
    [Column("full_name")] public string? FullName { get; set; }

    public ICollection<Lesson> Lessons { get; set; } = new List<Lesson>();

    // вычисляемое значение, такого поля нет в БД
    [NotMapped] public string Display 
        => FullName ?? (string.IsNullOrEmpty(Name) ? $"id={Id}" : Name); 
}

[Table("lessontype")]
public class LessonType
{
    [Key, Column("id")] public short Id { get; set; }
    [Column("name")] public string Name { get; set; } = "";

    public ICollection<Lesson> Lessons { get; set; } = new List<Lesson>();
}

[Table("userevent")]
public class UserEvent
{
    [Key, Column("id")] public int Id { get; set; }
    [Column("title")] public string Title { get; set; } = "";
    [Column("description")] public string? Description { get; set; }
    [Column("enabled")] public bool Enabled { get; set; } = true;
    [Column("created_at")] public DateTime CreatedAt { get; set; }
    [Column("updated_at")] public DateTime UpdatedAt { get; set; }
}

[Table("lesson")]
public class Lesson
{
    [Key, Column("id")] public int Id { get; set; }
    [Column("timeslot_id")] public short? TimeslotId { get; set; }
    [Column("week_day_id")] public short? WeekDayId { get; set; }
    [Column("week_number")] public short? WeekNumber { get; set; }
    [Column("lesson_type_id")] public short? LessonTypeId { get; set; }
    [Column("classroom_id")] public int? ClassroomId { get; set; }
    [Column("academic_unit_id")] public int? AcademicUnitId { get; set; }
    [Column("teacher_id")] public int? TeacherId { get; set; }
    [Column("subject_id")] public int? SubjectId { get; set; }

    // навигационные свойства (подгружаются через Include)
    public Timeslot? Timeslot { get; set; }
    public WeekDay? WeekDay { get; set; }
    public LessonType? LessonType { get; set; }
    public Classroom? Classroom { get; set; }
    public AcademicUnit? AcademicUnit { get; set; }
    public Teacher? Teacher { get; set; }
    public Subject? Subject { get; set; }
}