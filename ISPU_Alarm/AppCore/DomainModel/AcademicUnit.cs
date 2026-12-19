namespace ISPU_Alarm.AppCore.DomainModel;

public class AcademicUnit
{
    public int Id { get; set; }
    public short StudyYear { get; set; }
    public string? SubNumber { get; set; }
    public string Name { get; set; } = "";
    public string FullName { get; set; } = "";
    public string Display => FullName;

    public ICollection<Lesson> Lessons { get; set; } = new List<Lesson>();
}
