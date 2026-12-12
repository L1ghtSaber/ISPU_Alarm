namespace ISPU_Alarm.AppCore.Interfaces.DTO;

public enum NormLessonTypeDto // зачем дублирование NormLessonType?
                                    // чтобы избавиться от зависимостей от DomainModel
{
    OTHER,
    LECTURE,
    SEMINAR,
    LAB,
    CREDIT,
    EXAM
}
