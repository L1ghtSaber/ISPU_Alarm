using ISPU_Alarm.AppCore.Interfaces.DTO;
using Opt = ISPU_Alarm.AppCore.Interfaces.DTO.EditorOptionCodes;

namespace ISPU_Alarm.AppCore.Helpers;

public static class EditorFormats
{
    // прежний формат семестра в черновиках
    public static string TermCode(SemesterDto t) => $"{(t.Term == 1 ? Opt.FirstWeek : Opt.SecondWeek)} сем. {t.StartYear % 100:00}-{(t.StartYear + 1) % 100:00} гг.";

    public static readonly string[] Days = ["ПН", "ВТ", "СР", "ЧТ", "ПТ", "СБ", "ВС"];
    public static readonly string[] Pairs = ["1 (08:00-09:35)", "2 (09:50-11:25)", "3 (11:40-13:15)",
        "4 (14:00-15:35)", "5 (15:50-17:25)", "6 (17:40-19:15)", "7 (19:25-21:00)"];
    public static readonly string[] Types = ["лек.", "сем.", "лаб.", "пр.", "зач.", "экз.", "конс.",
        "к.раб.", "к.пр.", "практ.", "др.", "д.зач."];

    public static readonly string[] Frequency = [Opt.Daily, Opt.Weekly, Opt.Monthly, Opt.Yearly];
    public static readonly string[] Kinds = [Opt.Standalone, Opt.Event, Opt.FirstLesson, Opt.WakeUp, Opt.Homework];
    public static string TimeText(int value) => $"{value / 60:00}:{value % 60:00}";
}
