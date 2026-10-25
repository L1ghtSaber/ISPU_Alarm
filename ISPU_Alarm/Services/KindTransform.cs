using Microsoft.Maui.Graphics;

namespace ISPU_Alarm.Services;

// для перевода типов занятий и подбора цвета
public static class KindTransform
{
    public static string ToRus(string? kind)
    {
        if (string.IsNullOrWhiteSpace(kind)) return "";

        var k = kind.Trim().ToLowerInvariant();
        
        return k switch
        {
            "lecture" or "lec" or "лекция" or "лек"
                => "лекция",

            "seminar" or "sem" or "семинар" or "сем" or "семинарское"
                or "семинарское/практическое занятие"
                or "практическое занятие" or "практика"
                => "семинарское/практическое занятие",

            "lab" or "лабораторная" or "лаб" or "лабораторная работа"
                => "лабораторная работа",

            "зач" or "зачёт" or "зачет" or "credit"
                => "зачёт",

            "экз" or "экзамен" or "exam"
                => "экзамен",

            "др" or "другое" or "other"
                => "другое",

            _ => kind.Trim()
        };
    }

    public static Color ToColor(string? kind)
    {
        var k = ToRus(kind);
        return k switch
        {
            "лекция" => Color.FromArgb("#FFD700"),
            "семинарское/практическое занятие" => Color.FromArgb("#00E5E5"),
            "лабораторная работа" => Color.FromArgb("#FF7A6B"),
            "зачёт" => Color.FromArgb("#4A90E2"),
            "экзамен" => Color.FromArgb("#8A2BE2"),
            _ => Color.FromArgb("#4CD964")
        };
    }
}