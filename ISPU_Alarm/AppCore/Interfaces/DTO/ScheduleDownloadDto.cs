using ISPU_Alarm.AppCore.Interfaces.Errors;
using ISPU_Alarm.AppCore.Enums;

namespace ISPU_Alarm.AppCore.Interfaces.DTO;

public record ScheduleDownloadDto(string ScheduleType, bool IsTeacher, string Target,
    List<ScheduleDownloadPageDto> Pages, bool IsPartial = false);

public sealed record ScheduleOwnerDto(string Name, string ExternalId, string? Faculty, string? Subgroup);

public record ScheduleDownloadPageDto(ScheduleOwnerDto Owner, List<ScheduleSlotDto>? Slots, AppError? ParseWarning)
{
    public SchedulePeriodDto? Period { get; init; }
}

public sealed record ImportSummaryDto(int PageCount, int LessonCount, bool IsPartial);

public sealed record ScheduleImportDto(string ScheduleType, bool IsTeacher, bool AcceptedPartial,
    IReadOnlyList<ImportPageDto> Pages);

public sealed record ImportPageDto(ScheduleOwnerDto Owner, SchedulePeriodDto? Period,
    int StartYear, int Term, IReadOnlyList<ScheduleSlotDto> Slots);

public record SchedulePeriodDto(string Header, DateOnly? Start, DateOnly? End, int? FirstAcademicWeek);

public record ScheduleSlotDto(int Week, int Day, int Number, string Text, string Kind)
{
    public DateOnly? Date { get; init; }
    public TimeSpan StartTime { get; init; }
    public TimeSpan EndTime { get; init; }
    public int RowSpan { get; init; } = 1;
    public bool IsContinuation { get; init; }

    public List<ScheduleLessonDto> Lessons { get; init; } = [];
}

public record ScheduleLessonDto(string Subject, NormLessonType Type, string Kind,
    List<string> Teachers, List<string> Groups, string Room, string Note,
    string SourceText, bool IsRecognized)
{
    public int? LessonId { get; init; }
}
