namespace ISPU_Alarm.AppCore.DomainModel;

public sealed class Melody
{
    public int Id { get; set; }
    public string Title { get; set; } = "";
    public string FileName { get; set; } = "";
    public string Path { get; set; } = "";
}
