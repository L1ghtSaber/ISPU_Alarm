namespace ISPU_Alarm.AppCore.DomainModel;

public class AcademicUnit
{
    public int Id { get; set; }
    public short? StudyYear { get; set; }
    public short? Number { get; set; }
    public string? Name { get; set; }
    public string? FullName { get; set; }

    public ICollection<Lesson> Lessons { get; set; } = new List<Lesson>();

    public string Display 
        => FullName ?? (string.IsNullOrEmpty(Name) ? $"id={Id}" : Name); 
}
