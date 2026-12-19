namespace ISPU_Alarm.AppCore.DomainModel;

public class Teacher
{
    public int Id { get; set; }
    public string Name { get; set; } = "";

    public ICollection<Lesson> Lessons { get; set; } = new List<Lesson>();
}
