using ISPU_Alarm.AppCore.Interfaces;

namespace ISPU_Alarm.AppCore.Helpers;

public class LessonTypeLocalizer
{
    private const string DefaultLang = "ru";

    private static readonly Dictionary<(string Lang, NormLessonType Type), string> _map = new()
    {
        [("ru", NormLessonType.LECTURE)] = "лекция",
        [("ru", NormLessonType.SEMINAR)] = "семинарское/практическое занятие",
        [("ru", NormLessonType.LAB)] = "лабораторная работа",
        [("ru", NormLessonType.CREDIT)] = "зачёт",
        [("ru", NormLessonType.EXAM)] = "экзамен",
        [("ru", NormLessonType.OTHER)] = "другое",
        
        [("en", NormLessonType.LECTURE)] = "lecture",
        [("en", NormLessonType.SEMINAR)] = "seminar",
        [("en", NormLessonType.LAB)] = "lab",
        [("en", NormLessonType.CREDIT)] = "credit",
        [("en", NormLessonType.EXAM)] = "exam",
        [("en", NormLessonType.OTHER)] = "other",
    };

    public static string ToDisplay(NormLessonType? type, string? raw = null, string? lang = null)
    {
        var l = lang ?? DefaultLang;

        NormLessonType type1;
        if (type == null) type1 = LessonTypeNormalizer.Parse(raw ?? "other");
        else type1 = type.Value;

        if (_map.TryGetValue((l, type1), out var s)) return s;
        if (_map.TryGetValue((DefaultLang, type1), out var d)) return d;

        return raw?.Trim() ?? "";
    }
    
    public static string ToAbbreviation(NormLessonType type, string? lang = null)
    {
        return (lang ?? DefaultLang, type) switch
        {
            ("ru", NormLessonType.LECTURE) => "лек.",
            ("ru", NormLessonType.SEMINAR) => "сем./пр.",
            ("ru", NormLessonType.LAB) => "лаб.",
            ("ru", NormLessonType.CREDIT) => "зач.",
            ("ru", NormLessonType.EXAM) => "экз.",
            ("ru", NormLessonType.OTHER) => "др.",

            ("en", NormLessonType.LECTURE) => "lec.",
            ("en", NormLessonType.SEMINAR) => "sem.",
            ("en", NormLessonType.LAB) => "lab.",
            ("en", NormLessonType.CREDIT) => "cred.",
            ("en", NormLessonType.EXAM) => "exam",
            ("en", NormLessonType.OTHER) => "other",

            _ => "др."
        };
    }
}
