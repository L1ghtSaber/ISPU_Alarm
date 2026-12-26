namespace ISPU_Alarm.AppCore.DomainModel;

public class Alarm
{
    public int Id { get; set; }
    public string Mode { get; set; } = "";
    public bool LostAnchor { get; set; }
    public int? AnchorEventId { get; set; }
    public int? SemesterId { get; set; }
    public bool UseQuestionnaire { get; set; }
    public int? DaysOfWeek { get; set; }
    public string? FromDate { get; set; }
    public string? ThroughDate { get; set; }
    public int OffsetMinutes { get; set; }
    public bool GameEnabled { get; set; }
    public bool SoundEnabled { get; set; } = true;
    public int? MelodyId { get; set; }
    public Melody? Melody { get; set; }
    public bool VibrationEnabled { get; set; } = true;
    public bool RepeatEnabled { get; set; }
    public int? RepeatIntervalSeconds { get; set; }
    public int? RepeatMaxCount { get; set; }
    public int? SnoozeSeconds { get; set; }
    public bool FlashlightBlink { get; set; }
}
