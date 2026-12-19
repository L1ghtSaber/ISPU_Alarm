namespace ISPU_Alarm.AppCore.DomainModel;

public class UserSettings
{
    public int Id { get; set; } = 1;
    public string? ThemeColor { get; set; }
    public bool ButtonSoundsEnabled { get; set; } = true;
    public string? FontFamily { get; set; }
    public bool NotificationsEnabled { get; set; } = true;
    public DateTime UpdatedAt { get; set; } = DateTime.UtcNow;
}
