using ISPU_Alarm.LayerBusinessLogic.Models;

namespace ISPU_Alarm.LayerBusinessLogic.Helpers;

public static class LessonTypeNormalizer
{
    public static NormalizedLessonType Parse(string? raw)
    {
        var k = raw.ToLowerInvariant().Replace(" ", "").Replace(".", "");

        return k switch
        {
            "lecture" or "lec" or "лекция" or "лек"
                => NormalizedLessonType.LECTURE,

            "seminar" or "sem" or "семинар" or "сем"
                or "семинарскоезанятие" or "семинарскоепрактическоезанятие"
                or "практическоезанятие" or "практика" or "пр" or "прраб"
                or "кпр" or "краб"
                => NormalizedLessonType.SEMINAR,

            "lab" or "лабораторная" or "лаб" or "лабораторнаяработа"
                => NormalizedLessonType.LAB,

            "зач" or "зачёт" or "зачет" or "credit" or "cred"
                => NormalizedLessonType.CREDIT,

            "экз" or "экзамен" or "exam" or "ex"
                => NormalizedLessonType.EXAM,

            _ => NormalizedLessonType.OTHER
        };
    }
}