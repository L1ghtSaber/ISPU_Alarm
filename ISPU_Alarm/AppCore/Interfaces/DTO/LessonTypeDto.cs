using ISPU_Alarm.AppCore.Enums;

namespace ISPU_Alarm.AppCore.Interfaces.DTO;

public class LessonTypeDto
{
    public short Id { get; set; }
    public string Name { get; set; } = "";
    public NormLessonType NormalizedType { get; set; } = NormLessonType.OTHER;
}
