using ISPU_Alarm.AppCore.Interfaces;

namespace ISPU_Alarm.AppCore.Helpers;

public static class LessonTypeNormalizer
{
    public static NormLessonType Parse(string? raw)
    {
        var k = raw.ToLowerInvariant()
            .Replace(" ", "").Replace(".", "")
            .Replace("/", "").Replace("\\", "")
            .Replace("_", "").Replace("ё", "е");

        return k switch
        {
            "lecture" or "lec" or "лекция" or "лек"
                => NormLessonType.LECTURE,

            "seminar" or "sem" or "семинар" or "сем"
                or "семинарскоезанятие" or "семинарскоепрактическоезанятие"
                or "практическоезанятие" or "практика" or "пр" or "прраб"
                or "кпр" or "краб" or "практ"
                => NormLessonType.SEMINAR,

            "lab" or "лабораторная" or "лаб" or "лабораторнаяработа"
                => NormLessonType.LAB,

            "зач" or "зачёт" or "зачет" or "credit" or "cred" or 
                "дзач" or "дзачет" or "дифференцированныйзачет"
                or "diffcredit" or "diffcred" or "gradedcredit"
                => NormLessonType.CREDIT,

            "экз" or "экзамен" or "exam" or "ex"
                or "конс" or "консульт" or "консультация"
                or "cons" or "consult" or "consultation"
                => NormLessonType.EXAM,

            _ => NormLessonType.OTHER
        };
    }
}
