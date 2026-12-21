using ISPU_Alarm.AppCore.Interfaces;

namespace ISPU_Alarm.PL.Helpers;

public static class LessonTypeColorizer
{
    private static readonly Color[] Palette =
    [
        Color.FromArgb("#FFD700"),
        Color.FromArgb("#00E5E5"),
        Color.FromArgb("#FF7A6B"),
        Color.FromArgb("#4A90E2"),
        Color.FromArgb("#8A2BE2"),
        Color.FromArgb("#4CD964")
    ];

    public static Color ToColor(NormLessonType type)
    {
        return type switch
        {
            NormLessonType.LECTURE => Palette[0],
            NormLessonType.SEMINAR => Palette[1],
            NormLessonType.LAB => Palette[2],
            NormLessonType.CREDIT => Palette[3],
            NormLessonType.EXAM => Palette[4],
            _ => Palette[5]
        };
    }
}
