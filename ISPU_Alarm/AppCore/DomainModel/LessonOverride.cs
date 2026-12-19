namespace ISPU_Alarm.AppCore.DomainModel;

public class LessonOverride
{
    public int LessonId { get; set; }
    public bool Hidden { get; set; }
    public int? ReplacementEventId { get; set; }
}
