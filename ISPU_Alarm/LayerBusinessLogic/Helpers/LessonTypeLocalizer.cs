using ISPU_Alarm.LayerBusinessLogic.Models;

namespace ISPU_Alarm.LayerBusinessLogic.Helpers;

public class LessonTypeLocalizer
{
    private const string DefaultLang = "ru";

    private static readonly Dictionary<(string Lang, NormalizedLessonType Type), string> _map = new()
    {
        [("ru", NormalizedLessonType.LECTURE)] = "лекция",
        [("ru", NormalizedLessonType.SEMINAR)] = "семинарское/практическое занятие",
        [("ru", NormalizedLessonType.LAB)] = "лабораторная работа",
        [("ru", NormalizedLessonType.CREDIT)] = "зачёт",
        [("ru", NormalizedLessonType.EXAM)] = "экзамен",
        [("ru", NormalizedLessonType.OTHER)] = "другое",
        
        [("en", NormalizedLessonType.LECTURE)] = "lecture",
        [("en", NormalizedLessonType.SEMINAR)] = "seminar",
        [("en", NormalizedLessonType.LAB)] = "lab",
        [("en", NormalizedLessonType.CREDIT)] = "credit",
        [("en", NormalizedLessonType.EXAM)] = "exam",
        [("en", NormalizedLessonType.OTHER)] = "other",
    };

    public static string ToDisplay(NormalizedLessonType? type, string? raw = null, string? lang = null)
    {
        var l = lang ?? DefaultLang;

        NormalizedLessonType type1;
        if (type == null) type1 = LessonTypeNormalizer.Parse(raw ?? "other");
        else type1 = type.Value;

        if (_map.TryGetValue((l, type1), out var s)) return s;
        if (_map.TryGetValue((DefaultLang, type1), out var d)) return d;

        return raw?.Trim() ?? "";
    }
}