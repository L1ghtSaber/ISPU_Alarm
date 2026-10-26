

using ISPU_Alarm.LayerBusinessLogic.Models;

namespace ISPU_Alarm.LayerPresentation.Helpers;

public static class LessonTypeColorizer
{
    public static Color ToColor(NormalizedLessonType type)
    {
        return type switch
        {
            NormalizedLessonType.LECTURE => Color.FromArgb("#FFD700"),
            NormalizedLessonType.SEMINAR => Color.FromArgb("#00E5E5"),
            NormalizedLessonType.LAB => Color.FromArgb("#FF7A6B"),
            NormalizedLessonType.CREDIT => Color.FromArgb("#4A90E2"),
            NormalizedLessonType.EXAM => Color.FromArgb("#8A2BE2"),
            _ => Color.FromArgb("#4CD964")
        };
    }
}