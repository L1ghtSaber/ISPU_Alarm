namespace ISPU_Alarm.AppCore.DomainModel;

public class Timeslot
{
    public short Id { get; set; }
    public TimeSpan StartTime { get; set; }
    public TimeSpan EndTime { get; set; }

    public ICollection<Lesson> Lessons { get; set; } = new List<Lesson>();
}
