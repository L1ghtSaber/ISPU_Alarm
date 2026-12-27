using ISPU_Alarm.AppCore.Enums;
using Opt = ISPU_Alarm.AppCore.Interfaces.DTO.EditorOptionCodes;

namespace ISPU_Alarm.AppCore.Helpers;

public static class AlarmModeCodes
{
    public static string Code(this AlarmMode value) => value switch
    {
        AlarmMode.STANDALONE => "standalone",
        AlarmMode.EVENT => "event",
        AlarmMode.FIRST_LESSON => "first_lesson",
        AlarmMode.WAKE_UP => "wake_up",
        AlarmMode.HOMEWORK => "homework",
        _ => throw new ArgumentOutOfRangeException()
    };

    public static AlarmMode? Parse(string? code) => code switch
    {
        "standalone" => AlarmMode.STANDALONE,
        "event" => AlarmMode.EVENT,
        "first_lesson" => AlarmMode.FIRST_LESSON,
        "wake_up" => AlarmMode.WAKE_UP,
        "homework" => AlarmMode.HOMEWORK,
        _ => null
    };

    public static string Draft(AlarmMode mode) => mode switch
    {
        AlarmMode.STANDALONE => Opt.Standalone,
        AlarmMode.EVENT => Opt.Event,
        AlarmMode.FIRST_LESSON => Opt.FirstLesson,
        AlarmMode.WAKE_UP => Opt.WakeUp,
        AlarmMode.HOMEWORK => Opt.Homework,
        _ => throw new ArgumentOutOfRangeException()
    };

    public static AlarmMode? FromDraft(string code) => code switch
    {
        Opt.Standalone => AlarmMode.STANDALONE,
        Opt.Event => AlarmMode.EVENT,
        Opt.FirstLesson => AlarmMode.FIRST_LESSON,
        Opt.WakeUp => AlarmMode.WAKE_UP,
        Opt.Homework => AlarmMode.HOMEWORK,
        _ => null
    };
}
