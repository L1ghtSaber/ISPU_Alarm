namespace ISPU_Alarm.AppCore.DomainModel;

public class Schedule
{
    public int Id { get; set; }
    public int SemesterId { get; set; }
    public string Source { get; set; } = "";
    public int ScheduleTypeId { get; set; }
    public int? AcademicUnitId { get; set; }
    public int? TeacherId { get; set; }
    public string? StartDate { get; set; }
    public string? EndDate { get; set; }
    public int? FirstAcademicWeek { get; set; }
    public string? SourceHeader { get; set; }
}
