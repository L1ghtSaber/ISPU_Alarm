using ISPU_Alarm.AppCore.Helpers;

namespace ISPU_Alarm.AppCore.Interfaces.DTO;

public sealed class ScheduleHistoryDto
{
    public int Id { get; set; }
    public int? SemesterId { get; set; }
    public string? ScheduleType { get; set; }
    public string? Target { get; set; }
    public string? ExternalId { get; set; }
    public string? Subgroup { get; set; }

    public bool MatchesTarget(string name)
    {
        if (name == QuestionnaireTargetNormalizer.EmptyTarget) return true;
        if (QuestionnaireTargetNormalizer.Equivalent(name, Target, Role == "student")) return true;
        if (Role != "student" || string.IsNullOrWhiteSpace(Subgroup) || Target == null) return false;
        string suffix = Subgroup.Replace('x', 'х').Replace('X', 'х');
        if (Target.EndsWith($"({suffix})", StringComparison.OrdinalIgnoreCase))
            return QuestionnaireTargetNormalizer.Equivalent(name, Target[..^(suffix.Length + 2)], true);
        return Target.EndsWith(suffix, StringComparison.OrdinalIgnoreCase) &&
            QuestionnaireTargetNormalizer.Equivalent(name, Target[..^suffix.Length], true);
    }

    public string? Role { get; set; }
    public DateTime FetchedAt { get; set; }
    public string Status { get; set; } = "";
    public bool IsActive { get; set; }
    public int? StudyYear { get; set; }
    public int LessonCount { get; set; }
    public int FullCount { get; set; }
    public int PartialCount { get; set; }
    public int PageCount { get; set; }
    public string? Error { get; set; }
}
