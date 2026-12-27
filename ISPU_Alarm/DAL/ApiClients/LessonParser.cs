using ISPU_Alarm.AppCore.Interfaces.Errors;
using ISPU_Alarm.AppCore.Helpers;
using ISPU_Alarm.AppCore.Interfaces.DTO;
using System.Text.RegularExpressions;

namespace ISPU_Alarm.DAL.ApiClients;

public record ParsedLesson(string Note, string Subject, string Professor, string Room, string Kind);

public static class LessonParser
{
    private const string START_PAREN_NOTE = @"^\s*\((.*?)\)\s*";
    private const string START_DATE_NOTE = @"^[Сс]\s*\d{1,2}\.\d{2}(?:\.\d{2,4})?\b";
    private const string START_ROOM_NOTE = @"^[Вв]\s*(?:[АБВГДСабвгдс]\s*)?\d{3}(?:\([\wа-яА-Я0-9]+\))?[А-Яа-яA-Za-z]?\b";
    private const string PROFS_REGEX = @"(?:[А-ЯЁ][а-яё]+\s+[А-ЯЁ]\.\s*(?:[А-ЯЁ]\.)?|\bКуратор\b|\bXX\b)(?:\s*,\s*(?:[А-ЯЁ][а-яё]+\s+[А-ЯЁ]\.\s*(?:[А-ЯЁ]\.)?|\bКуратор\b|\bXX\b))*";
    private const string ROOM_REGEX = @"[АБВГДСабвгдс]\d{3}(?:\([\wа-яА-Я0-9]+\))?[А-Яа-яA-Za-z]?";
    private const string LESSON_KIND_REGEX = @"\b(?:к\.(?:раб|пр|проект)\.?|лек\.|лаб\.|сем\.|конс\.|экз\.|зач\.|пр\.|практ\.)";

    private static ParsedLesson Segment(string text, bool includeKind)
    {
        var notes = new List<string>();
        foreach (var pattern in new[] { START_PAREN_NOTE, START_DATE_NOTE, START_ROOM_NOTE })
        {
            var m = Regex.Match(text, pattern);
            if (!m.Success) continue;
            notes.Add(m.Groups[pattern == START_PAREN_NOTE ? 1 : 0].Value.Trim());
            text = text[m.Length..].Trim();
            break;
        }

        var end = Regex.Match(text, ROOM_REGEX + @"\s*$");
        string room = end.Value.Trim();
        if (end.Success) text = text[..end.Index].Trim();
        
        
        
        text = Regex.Replace(text, @"\b([а-яё]+)\.\s*зач\.", m =>
            "дифференцированный".StartsWith(m.Groups[1].Value, StringComparison.OrdinalIgnoreCase)
                ? "зач."
                : m.Value, RegexOptions.IgnoreCase);
        
        
        
        var prof = Regex.Match(text, PROFS_REGEX);
        if (prof.Success)
        {
            string tail = text[(prof.Index + prof.Length)..].Trim();
            text = text[..prof.Index].Trim();
            if (room.Length == 0)
            {
                var match = Regex.Match(tail, ROOM_REGEX);
                room = match.Value;
                if (match.Success)
                    tail = (tail[..match.Index] + " " + tail[(match.Index + match.Length)..]).Trim();
            }
            notes.Add(tail);
        }

        text = Regex.Replace(text, @"[\s,;]+$", "");
        var kind = Regex.Match(text, LESSON_KIND_REGEX + @"\s*$");
        if (kind.Success && !includeKind)
            text = Regex.Replace(text[..kind.Index].Trim(), @"[\s,;]+$", "");
        return new(string.Join("; ", notes.Where(n => n.Length > 0)), text,
            prof.Success ? prof.Value.Trim() : "Н/Д", room, kind.Value.Trim());
    }

    public static ParsedLesson[] Parse(string text, bool includeKind = false, bool divideMultiple = false)
    {
        var parts = Split(text).Select(part => Segment(part, includeKind)).ToList();
        return Combine(parts, divideMultiple);
    }

    private static IEnumerable<string> Split(string text)
    {
        int depth = 0, start = 0;
        for (int i = 0; i <= text.Length; i++)
        {
            if (i < text.Length)
            {
                if (text[i] == '(') depth++;
                if (text[i] == ')' && depth > 0) depth--;
                if (text[i] != ';' || depth != 0) continue;
            }
            string part = text[start..i].Trim();
            if (part.Length > 0) yield return part;
            start = i + 1;
        }

    }

    private static ParsedLesson[] Combine(List<ParsedLesson> parts, bool divideMultiple)
    {
        var teachers = parts.Select(p => p.Professor).Where(t => t != "Н/Д").ToArray();
        var rooms = parts.Select(p => p.Room).Where(t => t.Length > 0).ToArray();
        if (divideMultiple && parts.Count > 1)
            return parts.Select(p => p with
            {
                Professor = p.Professor == "Н/Д" && teachers.Length == 1 ? teachers[0] : p.Professor,
                Room = p.Room.Length == 0 && rooms.Length == 1 ? rooms[0] : p.Room
            }).ToArray();

        string Join(Func<ParsedLesson,string> field, string sep = "; ") =>
            string.Join(sep, parts.Select(field).Where(t => t.Length > 0));
        return [new(Join(p => p.Note), Join(p => p.Subject),
            teachers.Length == 0 ? "Н/Д" : string.Join(", ", teachers),
            string.Join(", ", rooms), Join(p => p.Kind, ", "))];
    }

    public static List<ScheduleLessonDto> ParseSlot(string text, bool isTeacher, string owner, string fallbackKind)
    {
        var lessons = new List<ScheduleLessonDto>();
        foreach (string source in Split(text))
        {
            var lines = source.Split('\n', StringSplitOptions.TrimEntries | StringSplitOptions.RemoveEmptyEntries);
            if (lines.Length > 1 && lines.All(line => Regex.IsMatch(line, LESSON_KIND_REGEX)))
            {
                foreach (string line in lines) lessons.Add(ParseOne(line, isTeacher, owner, fallbackKind));
            }
            else lessons.Add(ParseOne(source, isTeacher, owner, fallbackKind));
        }
        return lessons;
    }

    private static ScheduleLessonDto ParseOne(string source, bool isTeacher, string owner, string fallbackKind)
    {
        string text = Regex.Replace(source, @"\s+", " ").Trim();
        var teachers = new List<string>();
        var groups = new List<string>();
        if (isTeacher)
        {
            teachers.Add(Normalize(owner, false));
            // после типа занятия у преподавателя перечислены группы, у группы - преподаватели
            var marker = Regex.Match(text, LESSON_KIND_REGEX, RegexOptions.RightToLeft);
            if (!marker.Success) return Unknown();
            int start = marker.Index + marker.Length;
            string tail = text[start..].Trim();
            var room = Regex.Match(tail, ROOM_REGEX + @"\s*$");
            string names = room.Success ? tail[..room.Index].Trim() : tail;
            if (!TryGroups(names, out var identified)) return Unknown();
            groups = identified;
            text = text[..start] + " " + room.Value;
        }
        else groups.Add(Normalize(owner, true));

        var part = Segment(text.Trim(), false);
        if (part.Subject.Length == 0 || part.Kind.Length == 0) return Unknown();
        if (!isTeacher)
        {
            if (part.Professor == "Н/Д") return Unknown();
            teachers.AddRange(part.Professor.Split(',', StringSplitOptions.TrimEntries)
                .Select(value => Normalize(value, false)).Distinct(StringComparer.OrdinalIgnoreCase));
        }

        var type = LessonTypeNormalizer.Parse(part.Kind);
        return new(part.Subject, type, part.Kind, teachers, groups, part.Room, part.Note, source, true);

        ScheduleLessonDto Unknown() => new("", LessonTypeNormalizer.Parse(fallbackKind), "",
            teachers, groups, "", "", source, false);
    }

    private static bool TryGroups(string text, out List<string> groups)
    {
        groups = [];
        string? course = null;
        foreach (string item in text.Split(',', StringSplitOptions.TrimEntries))
        {
            string token = Regex.Replace(item, @"\s+", "").Replace('–', '-').Replace('—', '-');
            var prefix = Regex.Match(token, @"^([1-5])-");
            if (prefix.Success) course = prefix.Groups[1].Value;
            else if (course == null || !Regex.IsMatch(token, @"^\d")) return false;
            string full = prefix.Success ? token : $"{course}-{token}";
            try
            {
                string name = QuestionnaireTargetNormalizer.Normalize(full, true);
                if (!groups.Contains(name, StringComparer.OrdinalIgnoreCase)) groups.Add(name);
            }
            catch (AppInputException) { return false; }
        }
        return groups.Count > 0;
    }

    private static string Normalize(string text, bool student)
    {
        try { return QuestionnaireTargetNormalizer.Normalize(text, student); }
        catch (AppInputException) { return text.Trim(); }
    }
}
