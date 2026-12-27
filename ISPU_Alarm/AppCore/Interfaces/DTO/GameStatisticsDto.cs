namespace ISPU_Alarm.AppCore.Interfaces.DTO;

public sealed class GameStatisticsDto
{
    public int GameId { get; set; }
    public string Name { get; set; } = "";
    public string ResultType { get; set; } = "points";
    public bool HigherIsBetter { get; set; } = true;
    public long? BestScore { get; set; }
    public bool Enabled { get; set; }
    public int Wins { get; set; }
    public int Losses { get; set; }
    public double? AverageScore { get; set; }
    public int Plays { get; set; }
    public int AlarmPlays { get; set; }
    public int FreePlays { get; set; }
    public long? MinScore { get; set; }
    public long? MaxScore { get; set; }
    public long? WorstScore => HigherIsBetter ? MinScore : MaxScore;
    public double? WinPercent => Wins + Losses == 0 ? null : 100.0 * Wins / (Wins + Losses);
}
