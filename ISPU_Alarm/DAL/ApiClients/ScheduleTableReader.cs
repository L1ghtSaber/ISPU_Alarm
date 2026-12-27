using ISPU_Alarm.AppCore.Interfaces.Errors;
using IElement = AngleSharp.Dom.IElement;
using IText = AngleSharp.Dom.IText;
using System.Globalization;
using System.Text.RegularExpressions;
using AngleSharp.Dom;
using ISPU_Alarm.AppCore.Interfaces.DTO;

namespace ISPU_Alarm.DAL.ApiClients;

internal static class ScheduleTableReader
{
    private static readonly string[] DayNames =
        ["понедельник", "вторник", "среда", "четверг", "пятница", "суббота", "воскресенье"];

    private const string DatePattern = @"\d{1,2}\.\d{1,2}\.\d{4}";
    private const string TimePattern = @"^(\d{1,2})[.:](\d{2})\s*[-–—]\s*(\d{1,2})[.:](\d{2})$";

    public static SchedulePeriodDto? ReadPeriod(IDocument page)
    {
        var header = page.QuerySelectorAll("span").Select(x => Text(x))
            .FirstOrDefault(x => x.StartsWith("Расписание ", StringComparison.OrdinalIgnoreCase)
                && x.Contains("начало", StringComparison.OrdinalIgnoreCase));
        if (header == null) return null;
        var start = Regex.Match(header, @"начало\s*:\s*(" + DatePattern + ")", RegexOptions.IgnoreCase);
        var end = Regex.Match(header, @"окончание\s*:\s*(" + DatePattern + ")", RegexOptions.IgnoreCase);
        var firstWeek = Regex.Match(header, @"\b([12])\s+недели\b", RegexOptions.IgnoreCase);
        return new(header, ParseDate(start.Groups[1].Value), ParseDate(end.Groups[1].Value),
            firstWeek.Success ? int.Parse(firstWeek.Groups[1].Value) : null);
    }

    public static List<ScheduleSlotDto> Read(IElement table)
    {
        var result = new List<ScheduleSlotDto>();
        var dates = new DateOnly?[7];
        var spans = new CellSpan?[7];
        int week = 0, number = 0;
        bool hasHeader = false, needsWeek = true;
        int rowCount = 0;

        foreach (var row in table.QuerySelectorAll("tr"))
        {
            if (row.ParentElement != table && row.ParentElement?.ParentElement != table) continue;
            var cells = row.Children.Where(x => x.LocalName is "td" or "th").ToArray();
            var texts = cells.Select(Text).ToArray();
            var dayHeaders = texts.Select(text => Regex.Replace(text, @"\s+", " ")).Select((text, index) => (text, index))
                .Where(x => DayNames.Any(day => x.text.Equals(day, StringComparison.OrdinalIgnoreCase)
                    || x.text.StartsWith(day + " ", StringComparison.OrdinalIgnoreCase))).ToArray();
            if (dayHeaders.Length == 7 || (dayHeaders.Length > 0 && row.ClassList.Contains("caption")))
            {
                if (spans.Any(x => x != null) || dayHeaders.Length != 7)
                    throw new SourceDataException(AppErrorCode.INVALID_WEEK_HEADER);
                for (int day = 0; day < 7; day++)
                {
                    string text = dayHeaders[day].text;
                    if (!text.StartsWith(DayNames[day], StringComparison.OrdinalIgnoreCase))
                        throw new SourceDataException(AppErrorCode.INVALID_WEEKDAY_ORDER);
                    string suffix = text[DayNames[day].Length..].Trim();
                    dates[day] = ParseDate(suffix);
                    if (suffix.Length > 0 && dates[day] == null)
                        throw new SourceDataException(AppErrorCode.INVALID_HEADER_DATE, suffix);
                    if (dates[day] is DateOnly date && ((int)date.DayOfWeek + 6) % 7 != day)
                        throw new SourceDataException(AppErrorCode.WEEKDAY_MISMATCH, suffix);
                }
                if (dates.Any(x => x.HasValue) && dates.Any(x => !x.HasValue))
                    throw new SourceDataException(AppErrorCode.MISSING_WEEK_DATES);
                if (dates[0] is DateOnly monday)
                    for (int day = 1; day < 7; day++)
                        if (dates[day] != monday.AddDays(day))
                            throw new SourceDataException(AppErrorCode.INVALID_DATE_ORDER);
                hasHeader = true;
                needsWeek = true;
                continue;
            }

            int timeIndex = Array.FindIndex(texts, text => Regex.IsMatch(text, TimePattern));
            if (timeIndex < 0)
            {
                if (row.HasAttribute("height")) throw new SourceDataException(AppErrorCode.TIME_RANGE_MISSING);
                continue;
            }
            if (!hasHeader) throw new SourceDataException(AppErrorCode.WEEK_HEADER_MISSING);
            if (timeIndex == 1 && int.TryParse(texts[0], out int newWeek) && newWeek > 0)
            {
                if (spans.Any(x => x != null)) throw new SourceDataException(AppErrorCode.SPAN_CROSSES_WEEKS);
                if (!needsWeek && dates.Any(x => x.HasValue))
                    throw new SourceDataException(AppErrorCode.WEEK_DATES_REQUIRED);
                week = newWeek;
                number = 0;
                needsWeek = false;
            }
            else if (timeIndex != 0 || needsWeek || week == 0)
                throw new SourceDataException(AppErrorCode.WEEK_NUMBER_MISSING);

            var match = Regex.Match(texts[timeIndex], TimePattern);
            var start = Clock(match.Groups[1].Value, match.Groups[2].Value);
            var end = Clock(match.Groups[3].Value, match.Groups[4].Value);
            if (end <= start) throw new SourceDataException(AppErrorCode.INVALID_LESSON_END);
            number++;
            rowCount++;

            int column = timeIndex + 1;
            for (int day = 0; day < 7; day++)
            {
                bool continuation = spans[day] != null;
                var span = spans[day];
                if (span == null)
                {
                    if (column >= cells.Length) throw new SourceDataException(AppErrorCode.INCOMPLETE_ROW);
                    var cell = cells[column++];
                    int width = Span(cell, "colspan"), height = Span(cell, "rowspan");
                    if (width != 1) throw new SourceDataException(AppErrorCode.UNSUPPORTED_COLUMN_SPAN);
                    span = new(Text(cell), Kind(cell), height, height);
                }
                if (span.Text.Length > 0)
                    result.Add(new(week, day + 1, number, span.Text, span.Kind)
                    {
                        Date = dates[day], StartTime = start, EndTime = end,
                        RowSpan = span.Height, IsContinuation = continuation
                    });
                spans[day] = span.Remaining > 1 ? span with { Remaining = span.Remaining - 1 } : null;
            }
            if (column != cells.Length) throw new SourceDataException(AppErrorCode.EXTRA_CELLS);
        }
        if (rowCount == 0 || spans.Any(x => x != null))
            throw new SourceDataException(AppErrorCode.INCOMPLETE_TABLE);
        return result;
    }

    private sealed record CellSpan(string Text, string Kind, int Height, int Remaining);

    private static int Span(IElement cell, string name)
    {
        var value = cell.GetAttribute(name);
        if (value == null) return 1;
        if (!int.TryParse(value, out int span) || span < 1)
            throw new SourceDataException(AppErrorCode.INVALID_SPAN, name);
        return span;
    }

    private static string Text(IElement element)
    {
        string Read(INode node) => node is IText ? Regex.Replace(node.TextContent, @"\s+", " ")
            : node is IElement e && e.LocalName == "br" ? "\n"
            : string.Concat(node.ChildNodes.Select(Read));
        return string.Join("\n", Read(element).Split('\n').Select(x => Regex.Replace(x, @"\s+", " ").Trim())
            .Where(x => x.Length > 0));
    }

    private static DateOnly? ParseDate(string value)
        => DateOnly.TryParseExact(value, new[] { "d.M.yyyy", "dd.MM.yyyy" }, CultureInfo.InvariantCulture,
            DateTimeStyles.None, out var date) ? date : null;

    private static TimeSpan Clock(string hours, string minutes)
    {
        int h = int.Parse(hours), m = int.Parse(minutes);
        if (h > 23 || m > 59) throw new SourceDataException(AppErrorCode.INVALID_TIME);
        return new TimeSpan(h, m, 0);
    }

    private static string Kind(IElement cell)
    {
        string text = Text(cell);
        if (Regex.IsMatch(text, @"\bзач\.", RegexOptions.IgnoreCase)) return "credit";
        if (Regex.IsMatch(text, @"\bэкз\.", RegexOptions.IgnoreCase)) return "exam";
        string style = Regex.Replace(cell.GetAttribute("style") ?? "", @"\s+", "").ToUpperInvariant();
        if (style.Contains("BACKGROUND:#FFFFCC")) return "lecture";
        if (style.Contains("BACKGROUND:#E5FFE5")) return "seminar";
        if (style.Contains("BACKGROUND:#FFEFFD")) return "lab";
        return "other";
    }
}
