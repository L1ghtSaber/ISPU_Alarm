using ISPU_Alarm.AppCore.Interfaces;

namespace ISPU_Alarm.AppCore.Helpers;

public static class LessonTypeNormalizer
{
    public static NormLessonType Parse(string? raw)
    {
        var k = raw.ToLowerInvariant().Replace(" ", "").Replace(".", "").Replace("/", "").Replace("\\", "");

        return k switch
        {
            "lecture" or "lec" or "лекция" or "лек"
                => NormLessonType.LECTURE,

            "seminar" or "sem" or "семинар" or "сем"
                or "семинарскоезанятие" or "семинарскоепрактическоезанятие"
                or "практическоезанятие" or "практика" or "пр" or "прраб"
                or "кпр" or "краб"
                => NormLessonType.SEMINAR,

            "lab" or "лабораторная" or "лаб" or "лабораторнаяработа"
                => NormLessonType.LAB,

            "зач" or "зачёт" or "зачет" or "credit" or "cred"
                => NormLessonType.CREDIT,

            "экз" or "экзамен" or "exam" or "ex"
                => NormLessonType.EXAM,

            _ => NormLessonType.OTHER
        };
    }
}
