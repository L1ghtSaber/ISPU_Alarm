namespace ISPU_Alarm.AppCore.Interfaces.DTO;

public sealed class AlarmReportDto
{
    public int Fired { get; init; }
    public int Missed { get; init; }
    public int Dismissed { get; init; }
    public double? DismissedPercent { get; init; }
    public double? AverageDismissSeconds { get; init; }
    public double AverageAlarmsPerDay { get; init; }
    public double? AverageAlarmsPerWakeUp { get; init; }
    public double? AverageSnoozes { get; init; }
    public double? AverageAttempts { get; init; }
    public int? BestGameId { get; init; }
    public string? BestGameName { get; init; }
    public double? BestGamePercent { get; init; }
}