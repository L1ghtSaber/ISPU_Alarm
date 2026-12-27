using ISPU_Alarm.AppCore.Enums;

namespace ISPU_Alarm.AppCore.Interfaces.DTO;

public class UserEventDto
{
    public int Id { get; set; }
    public EventKind Kind { get; set; }
    public string Title { get; set; } = "";
    public string? Description { get; set; }
    public bool Enabled { get; set; }
}
