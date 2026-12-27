using ISPU_Alarm.AppCore.Enums;

namespace ISPU_Alarm.AppCore.Helpers;

public static class EditorScopeCodes
{
    public static string Code(this EditorScope value) => value switch
    {
        EditorScope.ONE => "Одна запись",
        EditorScope.FILTER => "По фильтру",
        EditorScope.ALL => "Все записи",
        EditorScope.GENERATE => "По параметрам",
        _ => throw new ArgumentOutOfRangeException()
    };

    public static EditorScope? Parse(string? code) => code switch
    {
        "Одна запись" => EditorScope.ONE,
        "По фильтру" => EditorScope.FILTER,
        "Все записи" => EditorScope.ALL,
        "По параметрам" => EditorScope.GENERATE,
        _ => null
    };
}
