namespace ISPU_Alarm.AppCore.DomainModel;

public class Alarm
{
    public int Id { get; set; }
    public string Mode { get; set; } = "";
    public int? AnchorEventId { get; set; }
    public int OffsetMinutes { get; set; }
    public bool GameEnabled { get; set; }
    public bool SoundEnabled { get; set; } = true;
    public string? Melody { get; set; }
    public bool VibrationEnabled { get; set; } = true;
    public bool RepeatEnabled { get; set; }
    public int? RepeatIntervalSeconds { get; set; }
    public int? RepeatMaxCount { get; set; }
    public int? SnoozeSeconds { get; set; }
    public bool FlashlightBlink { get; set; }
}
