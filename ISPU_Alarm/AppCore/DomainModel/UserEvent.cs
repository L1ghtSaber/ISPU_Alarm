using ISPU_Alarm.AppCore.Enums;

namespace ISPU_Alarm.AppCore.DomainModel;

public class UserEvent
{
    public int Id { get; set; }
    public EventTiming? Timing { get; set; }
    public ICollection<EventPause> Pauses { get; set; } = [];
    public ICollection<EventException> Exceptions { get; set; } = [];
    public EventKind Kind { get; set; } = EventKind.LESSON;
    public string Title { get; set; } = "";
    public string? Description { get; set; }
    public bool Enabled { get; set; } = true;
    public DateTime CreatedAt { get; set; }
    public DateTime UpdatedAt { get; set; }
}
