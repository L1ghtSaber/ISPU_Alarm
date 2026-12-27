using ISPU_Alarm.AppCore.Enums;

namespace ISPU_Alarm.AppCore.Interfaces.DTO;

public class AlarmDto
{
    public int Id { get; set; }
    public AlarmMode Mode { get; set; }
    public int? SemesterId { get; set; }
    public bool UseQuestionnaire { get; set; }
    public int? DaysOfWeek { get; set; }
    public DateOnly? FromDate { get; set; }
    public DateOnly? ThroughDate { get; set; }
    public int? AnchorEventId { get; set; }
    public int OffsetMinutes { get; set; }
    public bool GameEnabled { get; set; }
    public bool SoundEnabled { get; set; }
    public int? MelodyId { get; set; }
    public bool VibrationEnabled { get; set; }
    public bool RepeatEnabled { get; set; }
    public int? RepeatIntervalSeconds { get; set; }
    public int? RepeatMaxCount { get; set; }
    public int? SnoozeSeconds { get; set; }
    public bool FlashlightBlink { get; set; }
    public bool LostAnchor { get; set; }
}
