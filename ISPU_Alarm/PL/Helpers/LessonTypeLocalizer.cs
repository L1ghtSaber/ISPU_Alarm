using System.Globalization;
using ISPU_Alarm.AppCore.Helpers;
using ISPU_Alarm.AppCore.Enums;
using ISPU_Alarm.Resources.Strings;

namespace ISPU_Alarm.PL.Helpers;

public static class LessonTypeLocalizer
{
    private static string Text(string key, string? lang)
    {
        var culture = lang == "en" ? CultureInfo.GetCultureInfo("en") : CultureInfo.InvariantCulture;
        return Schedule.ResourceManager.GetString(key, culture) ?? "";
    }

    public static string ToDisplay(NormLessonType? type, string? raw = null, string? lang = null)
    {
        var kind = type ?? LessonTypeNormalizer.Parse(raw ?? "other");
        return kind switch
        {
            NormLessonType.LECTURE => Text(nameof(Schedule.Lecture), lang),
            NormLessonType.SEMINAR => Text(nameof(Schedule.Seminar), lang),
            NormLessonType.LAB => Text(nameof(Schedule.Lab), lang),
            NormLessonType.CREDIT => Text(nameof(Schedule.Credit), lang),
            NormLessonType.EXAM => Text(nameof(Schedule.Exam), lang),
            NormLessonType.OTHER => Text(nameof(Schedule.Other), lang),
            _ => raw?.Trim() ?? ""
        };
    }

    public static string ToAbbreviation(NormLessonType type, string? lang = null)
    {
        if (lang is not (null or "ru" or "en")) return Text(nameof(Schedule.OtherShort), null);
        return type switch
        {
            NormLessonType.LECTURE => Text(nameof(Schedule.LectureShort), lang),
            NormLessonType.SEMINAR => Text(nameof(Schedule.SeminarShort), lang),
            NormLessonType.LAB => Text(nameof(Schedule.LabShort), lang),
            NormLessonType.CREDIT => Text(nameof(Schedule.CreditShort), lang),
            NormLessonType.EXAM => Text(nameof(Schedule.ExamShort), lang),
            NormLessonType.OTHER => Text(nameof(Schedule.OtherShort), lang),
            _ => Text(nameof(Schedule.OtherShort), null)
        };
    }
}
