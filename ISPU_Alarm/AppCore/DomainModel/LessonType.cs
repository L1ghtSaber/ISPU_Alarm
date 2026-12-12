namespace ISPU_Alarm.AppCore.DomainModel;

public class LessonType
{
    public short Id { get; set; }
    public string Name { get; set; } = "";

    public ICollection<Lesson> Lessons { get; set; } = new List<Lesson>();
}
