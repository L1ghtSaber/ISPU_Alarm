namespace ISPU_Alarm.AppCore.Interfaces.DTO;

public sealed record EditorEventDto(UserEventDto Event, EventTimingDto? Timing,
    AlarmDto? Alarm, LessonDto? Lesson, DateOnly? StartDate, DateOnly? EndDate,
    int? FirstAcademicWeek, int? StartsAt, bool Continuation);

public sealed record EditorGameDto(int Id, string Name, bool Alarm, string Outcome,
    DateTime StartedAt, DateTime? FinishedAt, long? Score);

public sealed record EditorHistoryDto(ScheduleHistoryDto History, string SourceUrl);

public sealed record EditorDraftDto(int Action, string Entity, string Mode, string Json);
public sealed record EditorSelectionDto(int Action, string Entity);
public sealed record EditorScheduleTypeDto(int Id, string SourceLabel);
public sealed record LessonOwnerDto(int? AcademicUnitId, int? TeacherId);
