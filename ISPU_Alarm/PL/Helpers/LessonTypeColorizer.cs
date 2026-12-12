using ISPU_Alarm.AppCore.Interfaces.DTO;

namespace ISPU_Alarm.PL.Helpers;

public static class LessonTypeColorizer
{
    public static Color ToColor(NormLessonTypeDto type)
    {
        return type switch
        {
            NormLessonTypeDto.LECTURE => Color.FromArgb("#FFD700"),
            NormLessonTypeDto.SEMINAR => Color.FromArgb("#00E5E5"),
            NormLessonTypeDto.LAB => Color.FromArgb("#FF7A6B"),
            NormLessonTypeDto.CREDIT => Color.FromArgb("#4A90E2"),
            NormLessonTypeDto.EXAM => Color.FromArgb("#8A2BE2"),
            _ => Color.FromArgb("#4CD964")
        };
    }
}
