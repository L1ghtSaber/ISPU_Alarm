namespace ISPU_Alarm.AppCore.Interfaces.DTO;

public class AcademicUnitDto
{
    public int Id { get; set; }
    public short? StudyYear { get; set; }
    public string? SubNumber { get; set; }
    public string? Name { get; set; }
    public string? FullName { get; set; }

    public string Display
        => FullName ?? (string.IsNullOrEmpty(Name) ? $"id={Id}" : Name);
}
