using ISPU_Alarm.AppCore.Enums;

namespace ISPU_Alarm.AppCore.Helpers;

public static class EditorEntityCodes
{
    public static string Code(this EditorEntity value) => value switch
    {
        EditorEntity.LESSON => "Занятие",
        EditorEntity.PERSONAL => "Личное событие",
        EditorEntity.ALARM => "Будильник",
        EditorEntity.TUNE => "Мелодия",
        EditorEntity.SLEEP => "Запись о сне",
        EditorEntity.HOMEWORK => "Запись о д/з",
        EditorEntity.GAME => "Игровая запись",
        EditorEntity.DOWNLOAD => "Загрузка расписания",
        EditorEntity.TEACHER => "Преподаватель",
        EditorEntity.ROOM => "Аудитория",
        EditorEntity.GROUP => "Группа / подгруппа",
        EditorEntity.SUBJECT => "Предмет",
        _ => throw new ArgumentOutOfRangeException()
    };

    public static EditorEntity? Parse(string? code) => code switch
    {
        "Занятие" => EditorEntity.LESSON,
        "Личное событие" => EditorEntity.PERSONAL,
        "Будильник" => EditorEntity.ALARM,
        "Мелодия" => EditorEntity.TUNE,
        "Запись о сне" => EditorEntity.SLEEP,
        "Запись о д/з" => EditorEntity.HOMEWORK,
        "Игровая запись" => EditorEntity.GAME,
        "Загрузка расписания" => EditorEntity.DOWNLOAD,
        "Преподаватель" => EditorEntity.TEACHER,
        "Аудитория" => EditorEntity.ROOM,
        "Группа / подгруппа" => EditorEntity.GROUP,
        "Предмет" => EditorEntity.SUBJECT,
        _ => null
    };
}
