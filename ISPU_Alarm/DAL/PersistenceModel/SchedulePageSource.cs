namespace ISPU_Alarm.DAL.PersistenceModel;

internal sealed class SchedulePageSource
{
    public int Id { get; set; }
    public int ImportId { get; set; }
    public int? ScheduleId { get; set; }
    public string PageKey { get; set; } = "";
    public string SelectionJson { get; set; } = "";
    public string Status { get; set; } = "";
    public bool IsActive { get; set; }
    public string? Error { get; set; }
}
