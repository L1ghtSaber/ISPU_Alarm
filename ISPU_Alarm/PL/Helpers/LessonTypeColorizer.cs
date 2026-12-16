using ISPU_Alarm.AppCore.Interfaces;

namespace ISPU_Alarm.PL.Helpers;

public static class LessonTypeColorizer
{
    public static Color ToColor(NormLessonType type)
    {
        return type switch
        {
            NormLessonType.LECTURE => Color.FromArgb("#FFD700"),
            NormLessonType.SEMINAR => Color.FromArgb("#00E5E5"),
            NormLessonType.LAB => Color.FromArgb("#FF7A6B"),
            NormLessonType.CREDIT => Color.FromArgb("#4A90E2"),
            NormLessonType.EXAM => Color.FromArgb("#8A2BE2"),
            _ => Color.FromArgb("#4CD964")
        };
    }
}
