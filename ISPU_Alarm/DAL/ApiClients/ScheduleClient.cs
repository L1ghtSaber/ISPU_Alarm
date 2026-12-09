using AngleSharp.Dom;
using AngleSharp.Html.Parser;

namespace ISPU_Alarm.DAL.ApiClients;

internal record Slot(int Week, int Day, int Number, string Text, string Kind);
internal record ScheduleGroup(string Faculty, string Year, string Group, string Subgroup, List<Slot> Slots)
{
    public string Name
    {
        get
        {
            string subgroup = Subgroup.All(c => c is 'x' or 'х')
                ? Subgroup.Replace('x', 'х')
                : Subgroup;
            char last = Group.LastOrDefault();
            bool brackets = subgroup.Length > 0 &&
                ((char.IsLetter(last) && subgroup.All(char.IsLetter)) ||
                 (char.IsDigit(last) && subgroup.All(char.IsDigit)));

            return brackets ? $"{Year}-{Group}({subgroup})" : $"{Year}-{Group}{subgroup}";
        }
    }

    public string PreviousName => $"{Faculty} / {Year} / {Group} / {Subgroup}";
}

internal static class ScheduleClient
{
    internal const string Url = "http://schedule.ispu.ru/";
    internal const string Prefix = "ctl00$ContentPlaceHolder1$";
    private static readonly string[] Fields =
        ["ddlSchedule", "ddlSubDivision", "ddlCorse", "ddlObjectValue", "rblSubGroup"];

    internal static Dictionary<string,string> Options(AngleSharp.Dom.IDocument page, string field)
    {
        var values = new Dictionary<string,string>();
        foreach (var node in page.QuerySelectorAll($"[name='{Prefix}{field}']"))
        {
            if (node.LocalName == "select")
            {
                foreach (var option in node.QuerySelectorAll("option"))
                    values[option.TextContent.Trim()] = option.GetAttribute("value")!;
            }
            else if (node.LocalName == "input")
            {
                var label = page.QuerySelector($"label[for='{node.Id}']") ?? node.NextElementSibling;
                if (label != null) values[label.TextContent.Trim()] = node.GetAttribute("value")!;
            }
        }
        if (values.Count == 0) throw new InvalidDataException($"Нет вариантов для {field}");
        return values;
    }

    internal static Dictionary<string,string> Form(AngleSharp.Dom.IDocument page)
    {
        var form = new Dictionary<string,string>();
        foreach (var key in new[] { "__VIEWSTATE", "__VIEWSTATEGENERATOR", "__EVENTVALIDATION" })
            form[key] = page.GetElementById(key)?.GetAttribute("value")
                ?? throw new InvalidDataException($"Сайт не вернул {key}");
        foreach (var node in page.QuerySelectorAll("select[name],input[checked][name]"))
        {
            var choice = node.LocalName == "select"
                ? node.QuerySelector("option[selected]") ?? node.QuerySelector("option") : node;
            if (choice != null) form[node.GetAttribute("name")!] = choice.GetAttribute("value") ?? "";
        }
        form[Prefix + "rblObject"] = "0";
        form["rs"] = "0";
        form["__EVENTARGUMENT"] = "";
        return form;
    }

    public static async Task<List<ScheduleGroup>> DownloadAsync(IProgress<string> progress)
    {
        using var http = new HttpClient();
        var parser = new HtmlParser();
        var groups = new List<ScheduleGroup>();
        using var root = parser.ParseDocument(await http.GetStringAsync(Url));
        await Visit(root, 0, []);
        return groups;

        async Task Visit(AngleSharp.Dom.IDocument page, int level, string[] path)
        {
            if (level == Fields.Length)
            {
                groups.Add(new(path[1], path[2], path[3], path[4], ReadTable(page)));
                progress.Report($"Загружено подгрупп: {groups.Count}");
                return;
            }
            string field = Fields[level], key = Prefix + field;
            var options = Options(page, field);
            if (level == 0 && !options.ContainsKey("постоянное"))
                throw new InvalidDataException("На сайте нет постоянного расписания");
            foreach (var (label, value) in options)
            {
                if (level == 0 && label != "постоянное") continue;
                var form = Form(page);
                string[] next = [..path, label];
                if (level > 0 && form.TryGetValue(key, out var active) && active == value)
                {
                    await Visit(page, level + 1, next);
                    continue;
                }
                form[key] = value;
                form["__EVENTTARGET"] = key;
                using var content = new FormUrlEncodedContent(form);
                using var response = await http.PostAsync(Url, content);
                response.EnsureSuccessStatusCode();
                using var updated = parser.ParseDocument(await response.Content.ReadAsStringAsync());
                if (!Form(updated).TryGetValue(key, out var selected) || selected != value)
                    throw new InvalidDataException("Сайт не подтвердил выбор " + string.Join(" / ", next));
                await Visit(updated, level + 1, next);
            }
        }
    }

    // аналог BeautifulSoup .string для вложенных тегов
    private static string? SingleText(AngleSharp.Dom.INode node)
    {
        while (node.ChildNodes.Length == 1) node = node.ChildNodes[0];
        return node is AngleSharp.Dom.IText ? node.TextContent.Trim() : null;
    }

    internal static List<Slot> ReadTable(AngleSharp.Dom.IDocument page)
    {
        var rows = page.QuerySelectorAll("#sheduleTable tr[height='30']");
        if (rows.Length != 14) throw new InvalidDataException($"Ожидалось 14 строк, получено {rows.Length}");
        var occupied = new bool[14,6];
        var result = new List<Slot>();
        for (int row = 0; row < 14; row++)
        {
            var cells = rows[row].QuerySelectorAll("td[width='150px']");
            int column = 0;
            for (int day = 0; day < 6; day++)
            {
                if (occupied[row, day]) continue;
                if (column >= cells.Length - 1) throw new InvalidDataException("Неполная строка расписания");
                var cell = cells[column++];
                var text = SingleText(cell);
                if (text == null) continue;
                string kind = cell.GetAttribute("style") switch
                {
                    "background:#FFFFCC" => "lecture",
                    "background:#E5FFE5" => "seminar",
                    _ => "lab"
                };
                int span = int.Parse(cell.GetAttribute("rowspan") ?? "1");
                if (span < 1 || row % 7 + span > 7) throw new InvalidDataException("Некорректный rowspan");
                for (int i = 0; i < span; i++)
                {
                    occupied[row+i,day] = true;
                    result.Add(new(row/7+1, day+1, row%7+i+1, text, kind));
                }
            }
        }
        return result;
    }
}
