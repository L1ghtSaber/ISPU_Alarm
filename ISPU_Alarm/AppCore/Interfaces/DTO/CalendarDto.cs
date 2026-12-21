namespace ISPU_Alarm.AppCore.Interfaces.DTO;

public sealed record CalendarDto(IReadOnlyList<CalendarRowDto> Rows, IReadOnlyList<PersonalOccurrenceDto> Personal);
public sealed record CalendarRowDto(short? Number, TimeSpan Start, TimeSpan End);
public sealed record PersonalOccurrenceDto(int Id, string Title, string? Description, DateTime Start, DateTime End);
