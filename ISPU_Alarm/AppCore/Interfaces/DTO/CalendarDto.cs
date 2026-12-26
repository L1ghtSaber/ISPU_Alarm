namespace ISPU_Alarm.AppCore.Interfaces.DTO;

public sealed record CalendarDto(IReadOnlyList<CalendarRowDto> Rows, IReadOnlyList<PersonalOccurrenceDto> Personal)
{
    public IReadOnlyList<AlarmOccurrenceDto> Alarms { get; init; } = [];
    public HashSet<(int Id, DateTime Start)> Cancelled { get; } = [];
    public HashSet<(int Id, DateTime Start)> Replaced { get; } = [];
}

public sealed record CalendarRowDto(short? Number, TimeSpan Start, TimeSpan End);
public sealed record PersonalOccurrenceDto(int Id, string Title, string? Description, DateTime Start, DateTime End,
    bool Cancelled = false);
public sealed record AlarmOccurrenceDto(int Id, string Title, DateTime Start, bool Cancelled);

public sealed class AlarmRuleDto
{
    public int Id { get; set; }
    public string Mode { get; set; } = "";
    public int? AnchorEventId { get; set; }
    public int? SemesterId { get; set; }
    public bool UseQuestionnaire { get; set; }
    public int? DaysOfWeek { get; set; }
    public string? FromDate { get; set; }
    public string? ThroughDate { get; set; }
    public int? ProfileMinutes { get; set; }
    public int OffsetMinutes { get; set; }
}
