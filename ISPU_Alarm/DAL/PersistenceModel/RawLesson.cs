namespace ISPU_Alarm.DAL.PersistenceModel;

internal sealed class RawLesson
{
    public int Id { get; set; }
    public int ImportId { get; set; }
    public int? PageId { get; set; }
    public short? WeekNumber { get; set; }
    public short? WeekDayId { get; set; }
    public int? SlotNumber { get; set; }
    public string? LessonDate { get; set; }
    public int? StartsAt { get; set; }
    public int? EndsAt { get; set; }
    public int RowSpan { get; set; } = 1;
    public int Part { get; set; }
    public string RawText { get; set; } = "";
    public string? ParsedJson { get; set; }
    public string ParseStatus { get; set; } = "";
    public string? ParseError { get; set; }
}
