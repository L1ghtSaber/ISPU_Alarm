using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;

namespace ISPU_Alarm.LayerBusinessLogic.Models;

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