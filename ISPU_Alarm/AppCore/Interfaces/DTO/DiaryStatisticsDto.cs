namespace ISPU_Alarm.AppCore.Interfaces.DTO;

public sealed class DiaryStatisticsDto
{
    public int RecordedDays { get; init; }
    public int? PlannedMinutes { get; init; }
    public double? AverageMinutes { get; init; }
    public double? DifferenceMinutes => AverageMinutes - PlannedMinutes;
    public double? DifferencePercent => PlannedMinutes > 0 ? 100.0 * DifferenceMinutes / PlannedMinutes : null;
    public ReportDayDto? Longest { get; init; }
    public ReportDayDto? Shortest { get; init; }
    public TimeSpan? AverageStart { get; init; }
    public TimeSpan? AverageEnd { get; init; }
    public double? MetSleepGoalPercent { get; init; }
    public double? ExceededHomeworkPercent { get; init; }
}