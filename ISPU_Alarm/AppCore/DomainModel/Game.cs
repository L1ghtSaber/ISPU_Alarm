namespace ISPU_Alarm.AppCore.DomainModel;

public class Game
{
    public int Id { get; set; }
    public string Name { get; set; } = "";
    public string ResultType { get; set; } = "points";
    public bool HigherIsBetter { get; set; } = true;
    public bool Enabled { get; set; } = true;
    public DateTime UpdatedAt { get; set; } = DateTime.UtcNow;
}
