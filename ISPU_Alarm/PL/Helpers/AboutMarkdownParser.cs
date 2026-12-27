using System.Diagnostics;
using System.Text;
using System.Text.RegularExpressions;
using ISPU_Alarm.AppCore.Interfaces.Errors;

namespace ISPU_Alarm.PL.Helpers;

internal static partial class AboutMarkdownParser
{
    internal sealed record Section(string Title, List<Block> Blocks);
    internal sealed record Block(string Text, bool IsHeading = false);

    [GeneratedRegex(@"^(#{1,6})(?:[ \t]+(.+))?$")]
    private static partial Regex Heading();

    [GeneratedRegex(@"\{#([^{}\r\n]*)\}")]
    private static partial Regex Identifier();

    [GeneratedRegex(@"\[([^\[\]\r\n]+)\]\(#([^()\s]+)\)")]
    private static partial Regex Link();

    internal static IReadOnlyList<Section> Parse(string markdown)
    {
        var sections = new List<Section>();
        var numbers = new Dictionary<string, string>(StringComparer.Ordinal);
        var counters = new int[6];
        var text = new StringBuilder();

        void FlushText()
        {
            if (text.Length == 0) return;
            string value = text.ToString().TrimEnd();
            if (value.Length > 0) sections[^1].Blocks.Add(new Block(value));
            text.Clear();
        }

        using var reader = new StringReader(markdown.TrimStart('\uFEFF'));
        int lineNumber = 0;
        while (reader.ReadLine() is { } line)
        {
            lineNumber++;
            line = line.Trim().Replace("**", "");
            var heading = Heading().Match(line);
            if (!heading.Success)
            {
                if (line.Length == 0 && text.Length == 0) continue;
                if (sections.Count == 0)
                    throw new SourceDataException(AppErrorCode.GUIDE_SECTION_EXPECTED, lineNumber);
                text.AppendLine(line);
                continue;
            }

            FlushText();
            int level = heading.Groups[1].Length;
            if (level > 1 && counters[level - 2] == 0)
                throw new SourceDataException(AppErrorCode.GUIDE_HEADING_LEVEL_SKIPPED, lineNumber);

            counters[level - 1]++;
            Array.Clear(counters, level, counters.Length - level);
            string number = string.Join(".", counters.Take(level));
            string title = Identifier().Replace(heading.Groups[2].Value, match =>
            {
                string id = match.Groups[1].Value.Trim();
                if (id.Length == 0 || !numbers.TryAdd(id, number))
                {
                    Debug.WriteLine($"Неоднозначный идентификатор '{id}' в строке {lineNumber}.");
                    numbers[id] = "?";
                }
                return "";
            }).Trim();

            if (title.Length == 0)
                throw new SourceDataException(AppErrorCode.GUIDE_HEADING_EMPTY, lineNumber);
            if (level == 1) sections.Add(new Section($"{number} {title}", []));
            else sections[^1].Blocks.Add(new Block($"{number}) {title}", true));
        }
        FlushText();
        if (sections.Count == 0)
            throw new SourceDataException(AppErrorCode.GUIDE_SECTIONS_MISSING);

        string Resolve(string id)
        {
            if (numbers.TryGetValue(id, out var number)) return number;
            Debug.WriteLine($"В руководстве нет пункта '{id}'.");
            return "?";
        }

        // ссылки могут вести к заголовкам ниже по тексту
        foreach (var section in sections)
        {
            var blocks = section.Blocks;
            for (int i = 0; i < blocks.Count; i++)
            {
                if (blocks[i].IsHeading) continue;
                string value = Link().Replace(blocks[i].Text, match =>
                    $"{match.Groups[1].Value} (п. {Resolve(match.Groups[2].Value)})");
                value = Identifier().Replace(value, match => Resolve(match.Groups[1].Value.Trim()));
                blocks[i] = new Block(value);
            }
        }
        return sections;
    }
}
