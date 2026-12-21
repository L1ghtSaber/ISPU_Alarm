using ISPU_Alarm.AppCore.DomainModel;
using ISPU_Alarm.AppCore.Interfaces.DTO;

namespace ISPU_Alarm.PL.ViewModels;

public enum EditorMode { CREATE, UPDATE, DELETE }

public sealed record EditorRequest(EditorMode Mode, EventKind Kind, DateTime Start, DateTime End,
    short? Pair, int? SemesterId, ScheduleOwnerDto? Owner, bool IsTeacher, string? ScheduleType,
    ScheduleLessonDto? Lesson = null, PersonalOccurrenceDto? Personal = null)
{
    public int? EventId => Lesson?.LessonId ?? Personal?.Id;
}
