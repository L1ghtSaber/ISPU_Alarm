namespace ISPU_Alarm.AppCore.Interfaces.DTO;

public class MelodyDto
{
    public int Id { get; set; }
    public string Title { get; set; } = "";
    public string FileName { get; set; } = "";
    public string Path { get; set; } = "";
    public int Uses { get; set; }
}
