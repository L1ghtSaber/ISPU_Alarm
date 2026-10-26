using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;

namespace ISPU_Alarm.LayerBusinessLogic.Models;

[Table("timeslot")]
public class Timeslot
{
    [Key, Column("id")] public short Id { get; set; }
    [Column("start_time")] public TimeSpan StartTime { get; set; }
    [Column("end_time")] public TimeSpan EndTime { get; set; }

    public ICollection<Lesson> Lessons { get; set; } = new List<Lesson>();
}