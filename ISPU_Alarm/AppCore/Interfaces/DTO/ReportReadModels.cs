namespace ISPU_Alarm.AppCore.Interfaces.DTO;

public sealed record ReportLessonDto(int SemesterId, int LessonId, SchedulePeriodDto Period,
    ScheduleSlotDto Slot, string? Subject, IReadOnlyList<string> Participants, bool Replaced);

public sealed class ReportAlarmDto
{
    public int SessionId { get; set; }
    public bool Fired { get; set; }
    public string Outcome { get; set; } = "";
    public long? ElapsedSeconds { get; set; }
    public int Snoozes { get; set; }
    public int Attempts { get; set; }
    public int? GameId { get; set; }
    public string? GameName { get; set; }
    public bool WonLastAttempt { get; set; }
}
