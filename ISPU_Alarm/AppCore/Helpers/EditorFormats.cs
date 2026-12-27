using ISPU_Alarm.AppCore.Interfaces.DTO;
using Opt = ISPU_Alarm.AppCore.Interfaces.DTO.EditorOptionCodes;

namespace ISPU_Alarm.AppCore.Helpers;

public static class EditorFormats
{
    // прежний формат семестра в черновиках
    public static string TermCode(SemesterDto t) => $"{(t.Term == 1 ? Opt.FirstWeek : Opt.SecondWeek)} сем. {t.StartYear % 100:00}-{(t.StartYear + 1) % 100:00} гг.";

    public static readonly string[] Frequency = [Opt.Daily, Opt.Weekly, Opt.Monthly, Opt.Yearly];
    public static readonly string[] Kinds = [Opt.Standalone, Opt.Event, Opt.FirstLesson, Opt.WakeUp, Opt.Homework];
    public static string TimeText(int value) => $"{value / 60:00}:{value % 60:00}";
}
