using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;

namespace ISPU_Alarm.AppCore.DomainModel;

[Table("subject")]
public class Subject
{
    [Key, Column("id")] public int Id { get; set; }
    [Column("name")] public string Name { get; set; } = "";

    public ICollection<Lesson> Lessons { get; set; } = new List<Lesson>();
}