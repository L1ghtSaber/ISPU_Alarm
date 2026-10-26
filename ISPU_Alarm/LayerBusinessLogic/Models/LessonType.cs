using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;

namespace ISPU_Alarm.LayerBusinessLogic.Models;

[Table("lessontype")]
public class LessonType
{
    [Key, Column("id")] public short Id { get; set; }
    [Column("name")] public string Name { get; set; } = "";

    public ICollection<Lesson> Lessons { get; set; } = new List<Lesson>();
}