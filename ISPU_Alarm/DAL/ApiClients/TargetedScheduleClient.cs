using AngleSharp.Dom;
using System.Text.RegularExpressions;
using AngleSharp.Html.Parser;
using ISPU_Alarm.AppCore.Helpers;
using ISPU_Alarm.AppCore.Interfaces.DTO;

namespace ISPU_Alarm.DAL.ApiClients;

internal static class TargetedScheduleClient
{
    private sealed record FormOption(string Label, string Value);

    private const string TypeField = "ddlSchedule";
    private const string RoleField = "rblObject";
    private const string FacultyField = "ddlSubDivision";
    private const string CourseField = "ddlCorse";
    private const string ObjectField = "ddlObjectValue";
    private const string SubgroupField = "rblSubGroup";

    public static async Task<List<string>> GetScheduleTypesAsync(CancellationToken cancellationToken)
    {
        using var session = new Session(cancellationToken);
        using var root = await session.OpenAsync().ConfigureAwait(false);
        return RequiredOptions(root, TypeField).Select(x => x.Label).Distinct().ToList();
    }

    public static async Task<ScheduleDownloadDto> DownloadAsync(string scheduleType, bool isTeacher,
        string target, IProgress<string>? progress, CancellationToken cancellationToken)
    {
        using var session = new Session(cancellationToken);
        using var root = await session.OpenAsync().ConfigureAwait(false);
        var types = RequiredOptions(root, TypeField);
        var type = SingleOption(types, x => SameText(x.Label, scheduleType),
            $"Тип расписания «{scheduleType}»", TypeField);
        using var changedType = await session.ChooseAsync(root, TypeField, type).ConfigureAwait(false);
        var typed = changedType ?? root;

        var roles = RequiredOptions(typed, RoleField);
        var role = SingleOption(roles, x => isTeacher
            ? x.Label.Contains("преподавател", StringComparison.OrdinalIgnoreCase)
            : x.Label.Contains("студент", StringComparison.OrdinalIgnoreCase)
                || x.Label.Contains("групп", StringComparison.OrdinalIgnoreCase),
            isTeacher ? "Режим преподавателя" : "Режим группы", RoleField);
        using var changedRole = await session.ChooseAsync(typed, RoleField, role).ConfigureAwait(false);
        var page = changedRole ?? typed;
        if (SelectedValue(page, TypeField) != type.Value)
            throw new InvalidDataException("При выборе режима сайт изменил тип расписания. Требуется проверка формы.");

        bool allTargets = target == QuestionnaireTargetNormalizer.EmptyTarget;
        var pages = new List<ScheduleDownloadPageDto>();
        var owners = new HashSet<string>(StringComparer.Ordinal);
        var selection = new Dictionary<string, FormOption>
        {
            [TypeField] = type,
            [RoleField] = role
        };
        progress?.Report("Поиск расписания...");
        await Visit(page, 0, selection).ConfigureAwait(false);
        if (allTargets && pages.Count == 0)
            throw new InvalidDataException($"Для типа «{type.Label}» нет доступных расписаний выбранной роли.");
        if (pages.Count == 0)
            throw new InvalidDataException($"Не найдено расписание «{type.Label}» для «{target}».");
        if (!allTargets && owners.Count > 1)
            throw new InvalidDataException($"Найдено несколько совпадений для «{target}». Нужен однозначный выбор подразделения или объекта на сайте.");
        return new(type.Label, isTeacher, target, pages);

        async Task Visit(IDocument current, int level, Dictionary<string, FormOption> path)
        {
            cancellationToken.ThrowIfCancellationRequested();
            if (level < 2)
            {
                string field = level == 0 ? FacultyField : CourseField;
                var options = Options(current, field);
                if (options.Count == 0)
                {
                    if (!isTeacher) return;
                    await Visit(current, level + 1, path).ConfigureAwait(false);
                    return;
                }
                if (isTeacher && field == FacultyField)
                {
                    var all = options.FirstOrDefault(x => SameText(x.Label, "все подразделения"));
                    if (all != null) options = [all];
                }
                foreach (var option in options)
                {
                    if (!allTargets && !isTeacher && field == CourseField && !CouldBeCourse(option.Label, target)) continue;
                    using var changed = await session.ChooseAsync(current, field, option).ConfigureAwait(false);
                    await Visit(changed ?? current, level + 1, Extend(path, field, option)).ConfigureAwait(false);
                }
                return;
            }

            var objects = Options(current, ObjectField);
            if (objects.Count == 0 && current.QuerySelector($"[name='{ScheduleSite.Prefix}{ObjectField}']") == null)
                throw new InvalidDataException($"Не найден список групп или преподавателей в режиме {(isTeacher ? "преподавателя" : "группы")}");
            foreach (var option in objects)
            {
                cancellationToken.ThrowIfCancellationRequested();
                string year = path.TryGetValue(CourseField, out var course) ? CourseName(course.Label) : "";
                string faculty = path.TryGetValue(FacultyField, out var division) ? division.Label : "";
                if (isTeacher)
                {
                    if (!allTargets && !QuestionnaireTargetNormalizer.Equivalent(option.Label, target, false)) continue;
                    if (owners.Contains(option.Value)) continue;
                    using var changed = await session.ChooseAsync(current, ObjectField, option).ConfigureAwait(false);
                    var selected = changed ?? current;
                    if (owners.Add(option.Value))
                        AddPage(selected, Extend(path, ObjectField, option));
                    continue;
                }

                string baseName = new ScheduleGroup(faculty, year, option.Label, "", []).Name;
                bool wholeGroup = allTargets || QuestionnaireTargetNormalizer.Equivalent(baseName, target, true);
                if (!wholeGroup && !ComparableGroup(target).StartsWith(ComparableGroup(baseName), StringComparison.Ordinal))
                    continue;
                using var changedGroup = await session.ChooseAsync(current, ObjectField, option).ConfigureAwait(false);
                var groupPage = changedGroup ?? current;
                var groupPath = Extend(path, ObjectField, option);
                var subgroups = Options(groupPage, SubgroupField);
                if (subgroups.Count == 0)
                {
                    if (!wholeGroup) continue;
                    owners.Add(OwnerKey(path, option));
                    AddPage(groupPage, groupPath);
                    continue;
                }
                foreach (var subgroup in subgroups)
                {
                    string name = new ScheduleGroup(faculty, year, option.Label, subgroup.Label, []).Name;
                    if (!wholeGroup && !QuestionnaireTargetNormalizer.Equivalent(name, target, true)) continue;
                    using var changedSubgroup = await session.ChooseAsync(groupPage, SubgroupField, subgroup).ConfigureAwait(false);
                    owners.Add(OwnerKey(path, option));
                    AddPage(changedSubgroup ?? groupPage, Extend(groupPath, SubgroupField, subgroup));
                }
            }
        }

        void AddPage(IDocument selected, Dictionary<string, FormOption> path)
        {
            foreach (var (field, option) in path)
                if (SelectedValue(selected, field) != option.Value)
                    throw new InvalidDataException($"Сайт не подтвердил выбранное значение {FieldName(field)}: {option.Label}");

            var table = selected.QuerySelector("table#sheduleTable");
            List<ScheduleSlotDto>? slots = null;
            string? warning = null;
            var period = ScheduleTableReader.ReadPeriod(selected);
            if (table == null)
                warning = "Таблица расписания не найдена.";
            else
            {
                try { slots = ScheduleTableReader.Read(table); }
                catch (Exception ex) when (ex is InvalidDataException or FormatException or OverflowException)
                {
                    warning = "Формат таблицы отличается от ожидаемого: " + ex.Message;
                }
            }

            var item = path[ObjectField];
            string? faculty = path.GetValueOrDefault(FacultyField)?.Label;
            string? subgroup = path.GetValueOrDefault(SubgroupField)?.Label;
            string name = isTeacher ? item.Label : new ScheduleGroup(faculty ?? "",
                CourseName(path[CourseField].Label), item.Label, subgroup ?? "", []).Name;
            string id = isTeacher ? item.Value : OwnerKey(path, item);
            var owner = new ScheduleOwnerDto(name, id, faculty, subgroup);
            if (slots != null)
                foreach (var slot in slots)
                    slot.Lessons.AddRange(LessonParser.ParseSlot(slot.Text, isTeacher, name, slot.Kind));
            pages.Add(new(owner, slots, warning) { Period = period });
            progress?.Report($"Получено страниц расписания: {pages.Count}");
        }
    }

    private static string FieldName(string field) => field switch
    {
        TypeField => "расписания",
        RoleField => "роли",
        FacultyField => "подразделения",
        CourseField => "курса",
        ObjectField => "группы или преподавателя",
        SubgroupField => "подгруппы",
        _ => "поля"
    };

    private static string ComparableGroup(string value)
    {
        try { return QuestionnaireTargetNormalizer.Normalize(value, true).ToUpperInvariant(); }
        catch (ArgumentException) { return value.Trim().ToUpperInvariant(); }
    }

    private static string CourseName(string label)
    {
        string first = label.Trim().Split(' ', StringSplitOptions.RemoveEmptyEntries).FirstOrDefault() ?? "";
        return int.TryParse(first, out _) ? first : label;
    }

    private static bool CouldBeCourse(string label, string target)
    {
        return !int.TryParse(CourseName(label), out int year) || !int.TryParse(target.Split('-')[0], out int targetYear)
            || year == targetYear;
    }

    private static string OwnerKey(Dictionary<string, FormOption> path, FormOption option)
        => string.Join("/", new[] { FacultyField, CourseField }.Select(x => path.TryGetValue(x, out var v) ? v.Value : ""))
            + "/" + option.Value;

    private static Dictionary<string, FormOption> Extend(Dictionary<string, FormOption> path,
        string field, FormOption option)
        => new(path) { [field] = option };

    private static bool SameText(string a, string b)
        => string.Equals(a.Trim().Replace('ё', 'е').Replace('Ё', 'Е'), b.Trim().Replace('ё', 'е').Replace('Ё', 'Е'), StringComparison.OrdinalIgnoreCase);

    private static FormOption SingleOption(List<FormOption> options, Func<FormOption, bool> match,
        string description, string field)
    {
        var matches = options.Where(match).ToList();
        if (matches.Count == 1) return matches[0];
        throw new InvalidDataException($"{description}: найдено совпадений {matches.Count}. " +
            $"Доступные варианты {FieldName(field)}: {string.Join(", ", options.Select(x => x.Label))}");
    }

    private static List<FormOption> RequiredOptions(IDocument page, string field)
    {
        var options = Options(page, field);
        if (options.Count == 0) throw new InvalidDataException($"Нет вариантов для {FieldName(field)}");
        return options;
    }

    private static List<FormOption> Options(IDocument page, string field)
    {
        var options = new List<FormOption>();
        foreach (var node in page.QuerySelectorAll($"[name='{ScheduleSite.Prefix}{field}']"))
        {
            if (node.HasAttribute("disabled")) continue;
            if (node.LocalName == "select")
            {
                foreach (var option in node.QuerySelectorAll("option:not([disabled])"))
                    Add(option.TextContent, option.GetAttribute("value"));
            }
            else if (node.LocalName == "input" && SameText(node.GetAttribute("type") ?? "", "radio"))
            {
                var label = page.QuerySelectorAll("label").FirstOrDefault(x => x.GetAttribute("for") == node.Id)
                    ?? node.NextElementSibling;
                Add(label?.TextContent, node.GetAttribute("value"));
            }
        }
        return options;

        void Add(string? label, string? value)
        {
            string text = label?.Trim() ?? "";
            if (string.IsNullOrWhiteSpace(value) || text.Length == 0 || text is "-" or "–" or "—"
                || text.StartsWith("выберите", StringComparison.OrdinalIgnoreCase)) return;
            options.Add(new(text, value));
        }
    }

    private static string? SelectedValue(IDocument page, string field)
    {
        foreach (var node in page.QuerySelectorAll($"[name='{ScheduleSite.Prefix}{field}']"))
        {
            if (node.LocalName == "select")
                return (node.QuerySelector("option[selected]") ?? node.QuerySelector("option"))?.GetAttribute("value");
            if (node.LocalName == "input" && node.HasAttribute("checked"))
                return node.GetAttribute("value");
        }
        return null;
    }

    private sealed class Session(CancellationToken cancellationToken) : IDisposable
    {
        private readonly HttpClient _http = new() { Timeout = TimeSpan.FromSeconds(30) };
        private readonly HtmlParser _parser = new();
        private Uri _url = new(ScheduleSite.Url);

        public async Task<IDocument> OpenAsync()
        {
            using var response = await _http.GetAsync(_url, cancellationToken).ConfigureAwait(false);
            return await ReadAsync(response).ConfigureAwait(false);
        }

        public async Task<IDocument?> ChooseAsync(IDocument page, string field, FormOption option)
        {
            cancellationToken.ThrowIfCancellationRequested();
            if (SelectedValue(page, field) == option.Value) return null;
            string key = ScheduleSite.Prefix + field;
            var form = Form(page);
            form[key] = option.Value;
            form["__EVENTTARGET"] = PostBackTarget(page, field, option);
            using var content = new FormUrlEncodedContent(form);
            using var response = await _http.PostAsync(_url, content, cancellationToken).ConfigureAwait(false);
            var updated = await ReadAsync(response).ConfigureAwait(false);
            if (SelectedValue(updated, field) == option.Value) return updated;
            updated.Dispose();
            throw new InvalidDataException($"Сайт не подтвердил выбор {FieldName(field)}: {option.Label}");
        }

        private static string PostBackTarget(IDocument page, string field, FormOption option)
        {
            string key = ScheduleSite.Prefix + field;
            var node = page.QuerySelectorAll($"[name='{key}']").FirstOrDefault(x =>
                x.LocalName == "select" || x.GetAttribute("value") == option.Value);
            string handler = (node?.GetAttribute("onclick") ?? node?.GetAttribute("onchange") ?? "")
                .Replace("\\'", "'");
            var match = Regex.Match(handler, @"__doPostBack\(\s*'(?<target>[^']+)'");
            if (match.Success) return match.Groups["target"].Value;
            if (node?.LocalName == "input")
            {
                var index = Regex.Match(node.Id, @"_(\d+)$");
                if (index.Success) return key + "$" + index.Groups[1].Value;
            }
            return key;
        }

        private async Task<IDocument> ReadAsync(HttpResponseMessage response)
        {
            response.EnsureSuccessStatusCode();
            _url = response.RequestMessage?.RequestUri ?? _url;
            var html = await response.Content.ReadAsStringAsync(cancellationToken).ConfigureAwait(false);
            var page = _parser.ParseDocument(html);
            if (page.QuerySelector("input[name='__VIEWSTATE']") != null) return page;
            page.Dispose();
            throw new InvalidDataException("Сайт не вернул ожидаемую форму расписания.");
        }

        private static Dictionary<string, string> Form(IDocument page)
        {
            var values = new Dictionary<string, string>();
            foreach (var node in page.QuerySelectorAll("input[type='hidden'][name],select[name],input[checked][name]"))
            {
                if (node.HasAttribute("disabled")) continue;
                var choice = node.LocalName == "select"
                    ? node.QuerySelector("option[selected]") ?? node.QuerySelector("option") : node;
                if (choice != null) values[node.GetAttribute("name")!] = choice.GetAttribute("value") ?? "";
            }
            values["rs"] = "0";
            values["__EVENTARGUMENT"] = "";
            return values;
        }

        public void Dispose() => _http.Dispose();
    }
}
