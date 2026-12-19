using System.Globalization;
using System.Text.RegularExpressions;

namespace ISPU_Alarm.AppCore.Helpers;

public static class QuestionnaireTargetNormalizer
{
    public const string EmptyTarget = "–";

    public static string Normalize(string? value, bool isStudent)
    {
        var text = (value ?? "").Trim();
        if (text is "-" or "–" or "—") return EmptyTarget;
        return isStudent ? NormalizeGroup(text) : NormalizeTeacher(text);
    }

    private static string NormalizeGroup(string text)
    {
        text = Regex.Replace(text, @"\s+", "").Replace('–', '-').Replace('—', '-').Replace('‑', '-').Replace('−', '-');
        if (!Regex.IsMatch(text, @"^[1-5]-(?=[^()]*[0-9])[\p{L}0-9]+(?:-[\p{L}0-9]+)*(?:\([\p{L}0-9]+\))?$"))
            throw new ArgumentException("Введите группу в формате, например, 2-45 или 1-ТЭ-5ЭМ(х).");
        text = text.ToUpperInvariant();
        text = Regex.Replace(text, @"[XХ]{1,2}(?=\)?$)", m => new string('х', m.Length));
        return Regex.Replace(text, @"(?<=\d)М$", "м");
    }

    public static (short Year, string Group, string SubNumber) ParseSubgroup(string value)
    {
        string text = Normalize(value, true);
        var match = Regex.Match(text, @"^[1-5]-(?<group>.+?)(?:\((?<sub>[^()]+)\)|(?<sub>х{1,2}))$");
        if (!match.Success)
            throw new ArgumentException("Укажите подгруппу, например 1-41х, или выберите «–».");
        return ((short)(text[0] - '0'), match.Groups["group"].Value, match.Groups["sub"].Value);
    }

    private static string NormalizeTeacher(string text)
    {
        text = Regex.Replace(text, @"\s+", " ");
        var match = Regex.Match(text, @"^(?<surname>\p{L}+(?:[-’']\p{L}+)*)(?:\s+)(?<names>.+)$");
        if (!match.Success)
        {
            // фамилия и инициалы без пробела, если граница обозначена точкой
            match = Regex.Match(text, @"^(?<surname>\p{L}+(?:-\p{L}+)*?)(?<names>\p{L}\.\s*\p{L}\.?)$");
        }
        if (!match.Success) throw new ArgumentException("Введите фамилию и инициалы или полные имя и отчество.");
        var names = match.Groups["names"].Value;
        var parts = Regex.Match(names, @"^(?<i>\p{L})\.?\s*(?<o>\p{L})\.?$");
        if (!parts.Success)
            parts = Regex.Match(names, @"^(?<i>\p{L})[\p{L}-]*\.?\s+(?<o>\p{L})[\p{L}-]*\.?$");
        if (!parts.Success) throw new ArgumentException("Укажите имя и отчество или два инициала.");
        var culture = CultureInfo.GetCultureInfo("ru-RU");
        var surname = culture.TextInfo.ToTitleCase(match.Groups["surname"].Value.ToLower(culture));
        return $"{surname} {parts.Groups["i"].Value.ToUpper(culture)}.{parts.Groups["o"].Value.ToUpper(culture)}.";
    }

    public static bool Equivalent(string? a, string? b, bool isStudent)
    {
        if (string.Equals(a?.Trim(), b?.Trim(), StringComparison.OrdinalIgnoreCase)) return true;
        try { return string.Equals(Normalize(a, isStudent), Normalize(b, isStudent), StringComparison.OrdinalIgnoreCase); }
        catch (ArgumentException) { return false; }
    }
}
