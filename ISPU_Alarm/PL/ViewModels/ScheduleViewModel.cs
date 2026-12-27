using ISPU_Alarm.PL.Helpers;
using Opt = ISPU_Alarm.AppCore.Interfaces.DTO.EditorOptionCodes;
using ScheduleText = ISPU_Alarm.Resources.Strings.Schedule;
using ISPU_Alarm.Resources.Strings;
using ISPU_Alarm.PL.Interfaces;
using System.ComponentModel;
using System.Text.RegularExpressions;
using ISPU_Alarm.AppCore.Helpers;
using ISPU_Alarm.AppCore.Interfaces.DTO;
using ISPU_Alarm.AppCore.Interfaces.Services;
using ISPU_Alarm.AppCore.Enums;

namespace ISPU_Alarm.PL.ViewModels;

internal sealed record CalendarBlock(int Day, int First, int Last, int Layer, EditorRequest Item);

internal sealed record AlarmMarker(int Day, int Row, float Fraction, EditorRequest Item);

public sealed record ScheduleOption(string Text, bool Selected, ScheduleChoice? Choice = null, int? Days = null);

public sealed class ScheduleViewModel(IScheduleService service, IScheduleDownloadService downloads,
    ISchedulePreferences preferences) : INotifyPropertyChanged
{
    private List<ScheduleDownloadDto> _sources = [];
    private SemesterDto? _semester;
    private ScheduleOwnerDto? _draftOwner;
    private IReadOnlyList<ScheduleDownloadDto>? _pending;
    private int? _pendingSemester;

    internal void DownloadsChanged(int? semester, IReadOnlyList<ScheduleDownloadDto> sources)
    {
        _pendingSemester = semester;
        _pending = sources.Count == 0 ? null : sources;
    }

    private string _name = "";
    private bool _teacher;
    private DateOnly _anchor;
    private int _version;
    private bool _restore = true;
    private void Remember() => preferences.Save(_teacher, _name, _semester?.Id, new(Days, _layers.ToArray()));
    private readonly List<ScheduleChoice> _layers = [];
    internal IReadOnlyList<ScheduleChoice> Layers => _layers;
    internal List<ScheduleChoice> Choices { get; } = [];
    internal List<CalendarBlock> Blocks { get; } = [];
    internal List<AlarmMarker> Alarms { get; } = [];
    internal bool IsPreview { get; private set; }
    public CalendarDto Calendar { get; private set; } = new([], []);
    public DateOnly Start { get; private set; }
    public int Days { get; private set; } = 7;
    public bool Busy { get; private set; }
    public string Message { get; private set; } = "";
    public bool IsEmpty =>
        Calendar.Rows.Count > 0 &&
        _sources.Count == 0 &&
        Blocks.Count == 0 &&
        Alarms.Count == 0;
    public string Range => Start == default ? "" : $"{Start:dd.MM.yy} - {Start.AddDays(Days - 1):dd.MM.yy}";
    public event PropertyChangedEventHandler? PropertyChanged;
    private void Notify() => PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(null));

    public void Profile(bool teacher, string name)
    {
        if (_teacher != teacher || _name != name)
        {
            _restore = true;
            ++_version;
            Busy = false;
            Calendar = new([], []);
            Blocks.Clear();
            Alarms.Clear();
            _layers.Clear();
        }
        _teacher = teacher;
        _name = name;
    }

    public async Task LoadAsync(bool reset, int direction = 0, int? days = null)
    {
        int version = ++_version;
        Busy = true;
        Notify();
        try
        {
            if (reset || _layers.Count == 0)
            {
                var state = await downloads.GetDownloadSemestersAsync();
                if (version != _version) return;
                int? selected = state.SelectedId ?? state.CurrentId;
                var sources = _pending != null && _pendingSemester == selected
                    ? _pending.ToList() : await downloads.GetDownloadsAsync();
                if (version != _version) return;
                _pending = null;
                if (_semester?.Id != selected || _restore)
                {
                    var saved = preferences.Read(_teacher, _name, selected);
                    Days = saved?.Days is 3 or 7 or 14 ? saved.Days : 7;
                    _layers.Clear();
                    if (saved?.Layers != null) _layers.AddRange(saved.Layers.OfType<ScheduleChoice>().Take(3));
                    _restore = false;
                }
                _semester = state.Items.FirstOrDefault(s => s.Id == selected);
                _sources = sources;
                BuildChoices();
                var today = DateOnly.FromDateTime(DateTime.Now.AddHours(-4));
                _anchor = _semester is { CanDownload: false } past ? past.StartsOn : today;
            }
            Days = days ?? Days;
            int step = Days == 3 ? 1 : Days;
            _anchor = _anchor.AddDays(direction * step);
            Start = Days == 3 ? _anchor : AcademicCalendar.Monday(_anchor);
            if (Days == 14 && _semester != null)
            {
                var period = Sources(_layers[0]).SelectMany(d => d.Pages).FirstOrDefault()?.Period;
                if (AcademicCalendar.Week(Start, period?.Start ?? _semester.StartsOn, period?.FirstAcademicWeek ?? 1) == 2)
                    Start = Start.AddDays(-7);
            }
            var calendar = await service.GetCalendarAsync(Start, Days, _semester, _sources, _sources.Where(Mine).ToList());
            if (version != _version) return;
            Calendar = calendar;
            Project();
            if (days.HasValue) Remember();
        }
        catch (Exception ex)
        {
            if (version != _version) return;
            Blocks.Clear();
            Alarms.Clear();
            Calendar = new([], []);
            Message = string.Format(UiMessages.ScheduleReadFailed, ErrorMessages.Describe(ex));
        }
        finally
        {
            if (version == _version)
            {
                Busy = false;
                Notify();
            }
        }
    }

    private bool MatchesProfile(ScheduleDownloadDto source) => source.IsTeacher == _teacher &&
        _name != QuestionnaireTargetNormalizer.EmptyTarget &&
        QuestionnaireTargetNormalizer.Equivalent(_name, source.Target, !_teacher);

    private bool Mine(ScheduleDownloadDto source)
        => MatchesProfile(source) && !_ambiguous;

    private bool _ambiguous;
    private IEnumerable<ScheduleDownloadDto> Sources(ScheduleChoice choice)
        => _sources.Where(d => (choice.Mine ? Mine(d) : d.IsTeacher == choice.Teacher && d.Pages[0].Owner == choice.Owner)
            && (choice.Type == null || d.ScheduleType == choice.Type));

    private static bool SameLayer(ScheduleChoice a, ScheduleChoice b) =>
        a.Mine == b.Mine && a.Owner == b.Owner && a.Type == b.Type && (a.Mine || a.Teacher == b.Teacher);

    private int LayerIndex(ScheduleChoice choice)
    {
        for (int i = 0; i < _layers.Count; i++)
            if (SameLayer(_layers[i], choice)) return i;
        return -1;
    }

    private void BuildChoices()
    {
        Choices.Clear();
        string all = ScheduleText.AllTypesFormat, layer = ScheduleText.LayerFormat;
        string details = ScheduleText.OwnerDetailsFormat;
        string lecture = ScheduleText.LectureScheduleShort, regular = ScheduleText.RegularScheduleShort;
        string exam = ScheduleText.ExamScheduleShort, credit = ScheduleText.CreditScheduleShort;
        MatchEvaluator abbreviation = m => m.Groups[1].Value.ToLowerInvariant() switch
        {
            "лекционн" => lecture, "постоянн" => regular, "экзамен" => exam, _ => credit
        };
        string Short(string type) => Regex.Replace(type,
            @"\b(лекционн|постоянн|зач[её]т|экзамен)\p{L}*", abbreviation, RegexOptions.IgnoreCase);

        _ambiguous = _sources.Where(MatchesProfile).Select(d => d.Pages[0].Owner).Distinct().Skip(1).Any();
        void Add(bool mine, bool teacher, ScheduleOwnerDto? owner, string name, IEnumerable<ScheduleDownloadDto> items)
        {
            Choices.Add(new(mine, teacher, owner, null, string.Format(all, name)));
            foreach (var type in items.Select(d => d.ScheduleType).Distinct().Order())
                Choices.Add(new(mine, teacher, owner, type, string.Format(layer, name, Short(type))));
        }
        Add(true, _teacher, null, ScheduleText.Mine, _sources.Where(Mine));
        var owners = _sources.GroupBy(d => (d.IsTeacher, d.Pages[0].Owner)).OrderBy(g => g.Key.Owner.Name).ToList();
        var duplicates = owners.GroupBy(g => g.Key.Owner.Name).Where(g => g.Count() > 1).Select(g => g.Key).ToHashSet();
        foreach (var group in owners)
        {
            var owner = group.Key.Owner;
            string name = owner.Name;
            if (duplicates.Contains(name)) name += string.Format(details, owner.Faculty, owner.ExternalId, owner.Subgroup).TrimEnd();
            Add(false, group.Key.IsTeacher, owner, name, group);
        }
        var previous = _layers.ToArray();
        _layers.Clear();
        foreach (var old in previous)
        {
            var found = Choices.FirstOrDefault(c => SameLayer(c, old));
            if (found != null && LayerIndex(found) < 0) _layers.Add(found);
        }
        if (_layers.Count == 0) _layers.Add(Choices[0]);
    }

    private readonly string _twoWeeks = ScheduleText.TwoWeeks;
    private readonly string _oneWeek = ScheduleText.OneWeek;
    private readonly string _threeDays = ScheduleText.ThreeDays;

    public string PeriodName => PeriodText(Days);

    private string PeriodText(int days) => days switch
    {
        14 => _twoWeeks,
        7 => _oneWeek,
        _ => _threeDays
    };

    internal List<ScheduleOption> PeriodOptions() => new[] { 14, 7, 3 }
        .Select(days => new ScheduleOption(PeriodText(days), Days == days, Days: days)).ToList();

    internal List<ScheduleOption> LayerOptions(int index, string? value)
    {
        string query = value?.Trim() ?? "";
        var current = _layers.ElementAtOrDefault(index);
        return Choices.Where(c => (current != null || LayerIndex(c) < 0) &&
                (c.Caption.Contains(query, StringComparison.OrdinalIgnoreCase) ||
                 c.Type?.Contains(query, StringComparison.OrdinalIgnoreCase) == true))
            .Select(c => new ScheduleOption(c.Caption, current != null && SameLayer(c, current), c)).ToList();
    }

    internal void Select(int index, ScheduleChoice? choice)
    {
        if (Busy || index < 0 || index > _layers.Count || index >= 3 || Calendar.Rows.Count == 0) return;
        if (choice == null)
        {
            if (_layers.Count <= 1 || index == _layers.Count) return;
            _layers.RemoveAt(index);
        }
        else
        {
            var selected = Choices.FirstOrDefault(c => SameLayer(c, choice));
            if (selected == null) return;
            int previous = LayerIndex(selected);
            if (index == _layers.Count)
            {
                if (previous >= 0) return;
                _layers.Add(selected);
            }
            else
            {
                if (previous >= 0) _layers[previous] = _layers[index];
                _layers[index] = selected;
            }
        }
        Project();
        Remember();
        Notify();
    }

    private void Project()
    {
        Blocks.Clear();
        Alarms.Clear();
        var selected = Layers.Select(choice => Sources(choice).ToList()).ToList();
        _draftOwner = Layers[0].Owner ?? selected[0].FirstOrDefault()?.Pages[0].Owner ??
            new ScheduleOwnerDto(_name, "", null, null);
        int mine = _layers.FindIndex(c => c.Mine);
        if (mine >= 0)
        {
            foreach (var alarm in Calendar.Alarms)
            {
                var date = DateOnly.FromDateTime(alarm.Start.AddHours(-4));
                int day = date.DayNumber - Start.DayNumber;
                if (day < 0 || day >= Days) continue;
                var time = alarm.Start - date.ToDateTime(TimeOnly.MinValue);
                for (int r = 0; r < Calendar.Rows.Count; r++)
                {
                    var row = Calendar.Rows[r];
                    if (time >= row.End) continue;
                    // звонок на перемене относится к верхнему краю следующей пары
                    float fraction = (float)Math.Max(0, (time - row.Start).TotalSeconds / (row.End - row.Start).TotalSeconds);
                    Alarms.Add(new(day, r, fraction, new(EditorMode.UPDATE, EventKind.ALARM,
                        alarm.Start, alarm.Start, row.Number, _semester?.Id, null, _teacher, null,
                        Alarm: alarm, Cancelled: alarm.Cancelled, Day: day)));
                    break;
                }
            }
        }
        for (int day = 0; day < Days; day++)
        {
            var date = Start.AddDays(day);
            var midnight = date.ToDateTime(TimeOnly.MinValue);
            var seen = new HashSet<int>();
            for (int layer = 0; layer < Layers.Count; layer++)
            {
                if (layer == mine)
                {
                    foreach (var e in Calendar.Personal)
                    {
                        var rows = Enumerable.Range(0, Calendar.Rows.Count).Where(i =>
                            midnight + Calendar.Rows[i].Start < e.End && midnight + Calendar.Rows[i].End > e.Start).ToList();
                        if (rows.Count == 0)
                        {
                            // событие целиком на перемене относится к следующей паре
                            if (e.Start < midnight.AddHours(4) || e.Start >= midnight.AddHours(28)) continue;
                            int next = Calendar.Rows.ToList().FindIndex(r => midnight + r.Start >= e.End);
                            if (next < 0) continue;
                            rows.Add(next);
                        }
                        Blocks.Add(new(day, rows[0], rows[^1], layer, new(EditorMode.UPDATE, EventKind.PERSONAL,
                            e.Start, e.End, null, _semester?.Id, null, _teacher, null, Personal: e, Cancelled: e.Cancelled, Day: day)));
                    }
                }
                if (_semester == null) continue;
                foreach (var source in selected[layer])
                foreach (var page in source.Pages)
                foreach (var slot in page.Slots ?? [])
                {
                    if (!AcademicCalendar.Includes(_semester, page.Period, slot, date)) continue;
                    int first = 3 + slot.Number;
                    int last = Math.Min(10, first + slot.RowSpan - 1);
                    if (first is < 4 or > 10 || last < first) continue;
                    var end = last == first ? slot.EndTime : Calendar.Rows[last].End;
                    foreach (var lesson in slot.Lessons)
                    {
                        if (lesson.LessonId is not int id || Calendar.Replaced.Contains((id, midnight + slot.StartTime))
                            || !seen.Add(id)) continue;
                        Blocks.Add(new(day, first, last, layer, new(EditorMode.UPDATE, EventKind.LESSON,
                            midnight + slot.StartTime, midnight + end, (short)slot.Number, _semester.Id,
                            page.Owner, source.IsTeacher, source.ScheduleType, lesson,
                            Cancelled: Calendar.Cancelled.Contains((id, midnight + slot.StartTime)), Day: day)));
                    }
                }
            }
        }
        if (_ambiguous && Layers.Any(c => c.Mine) && Blocks.Count == 0 && Alarms.Count == 0)
        {
            Message = UiMessages.MultipleSchedules;
            return;
        }
        if (_sources.Count > 0 && Blocks.Count == 0 && Alarms.Count == 0 && selected.All(group => group.Count == 0))
        {
            Message = UiMessages.ProfileScheduleMissing;
            return;
        }
        Message = "";
    }

    internal bool HasOwnSchedule => _semester?.CanDownload == true && _sources.Any(Mine);

    internal string EditorWeek(EditorRequest request)
    {
        if (_semester == null || _semester.Id != request.SemesterId) return Opt.FirstWeek;
        var period = _sources.SelectMany(s => s.Pages).FirstOrDefault(p => p.Owner == request.Owner)?.Period;
        return AcademicCalendar.Week(DateOnly.FromDateTime(request.Start), period?.Start ?? _semester.StartsOn,
            period?.FirstAcademicWeek ?? 1) == 2 ? Opt.SecondWeek : Opt.FirstWeek;
    }

    internal string EditorTerm(int? id) => _semester is { } term && term.Id == id
        ? EditorFormats.TermCode(term) : Opt.Current;

    internal ScheduleViewModel LessonPreview(IReadOnlyList<EditorRequest> drafts, EditorRequest? source)
    {
        var date = DateOnly.FromDateTime(drafts[0].Start);
        int day = date.DayNumber - Start.DayNumber;
        var rows = Calendar.Rows.ToList();
        int first = rows.FindIndex(r => r.Number == drafts[0].Pair);
        int last = rows.FindIndex(r => r.Number == drafts[^1].Pair);
        bool context = source != null && day >= 0 && day < Days && first >= 0 && last >= first;
        if (context)
        {
            first = Math.Max(0, first - 1);
            last = Math.Min(rows.Count - 1, last + 1);
            rows = rows.GetRange(first, last - first + 1);
        }
        else
        {
            rows = drafts.Select(d => new CalendarRowDto(d.Pair, d.Start.TimeOfDay, d.End.TimeOfDay)).ToList();
        }

        var preview = new ScheduleViewModel(service, downloads, preferences)
        {
            IsPreview = true, Days = 1, Start = date, Calendar = new(rows, [])
        };
        foreach (var draft in drafts)
        {
            int row = rows.FindIndex(r => r.Number == draft.Pair);
            if (row >= 0) preview.Blocks.Add(new(0, row, row, 0, draft));
        }
        if (!context) return preview;

        // оставляем соседние записи в копии дня, исходное занятие уже заменено черновиком
        foreach (var block in Blocks)
        {
            if (block.Day != day || block.Last < first || block.First > last) continue;
            if (source?.EventId is int id && block.Item.EventId == id && block.Item.Kind == source.Kind &&
                block.Item.Start == source.Start) continue;
            preview.Blocks.Add(new(0, Math.Max(first, block.First) - first, Math.Min(last, block.Last) - first,
                block.Layer, block.Item));
        }
        foreach (var marker in Alarms)
            if (marker.Day == day && marker.Row >= first && marker.Row <= last)
                preview.Alarms.Add(new(0, marker.Row - first, marker.Fraction, marker.Item));
        return preview;
    }

    internal ScheduleViewModel EditorPreview(EditorRequest item)
    {
        var start = item.Start.TimeOfDay;
        var end = item.End - item.Start.Date;
        bool alarm = item.Kind == EventKind.ALARM;
        if (alarm || end <= start) end = start.Add(TimeSpan.FromHours(1));
        var preview = new ScheduleViewModel(service, downloads, preferences)
        {
            IsPreview = true, Days = 1, Start = DateOnly.FromDateTime(item.Start),
            Calendar = new([new CalendarRowDto(item.Pair, start, end)], [])
        };
        if (alarm) preview.Alarms.Add(new(0, 0, .5f, item));
        else preview.Blocks.Add(new(0, 0, 0, 0, item));
        return preview;
    }

    internal ScheduleViewModel? Preview(EditorRequest request)
    {
        int day = request.Day;
        bool Selected(EditorRequest item) => item.EventId == request.EventId && item.Start == request.Start;
        var target = Blocks.FirstOrDefault(b => b.Day == day && Selected(b.Item));
        var marker = Alarms.FirstOrDefault(a => a.Day == day && Selected(a.Item));
        if (target == null && marker == null) return null;
        int first = Math.Max(0, (target?.First ?? marker!.Row) - 1);
        int last = Math.Min(Calendar.Rows.Count - 1, (target?.Last ?? marker!.Row) + 1);
        var preview = new ScheduleViewModel(service, downloads, preferences)
        {
            IsPreview = true, Days = 1, Start = Start.AddDays(day),
            Calendar = new(Calendar.Rows.Skip(first).Take(last - first + 1).ToArray(), [])
        };
        foreach (var b in Blocks)
        {
            if (b.Day != day || b.Last < first || b.First > last) continue;
            preview.Blocks.Add(new(0, Math.Max(first, b.First) - first, Math.Min(last, b.Last) - first,
                b.Layer, Selected(b.Item) ? request : b.Item));
        }
        foreach (var a in Alarms)
            if (a.Day == day && a.Row >= first && a.Row <= last)
                preview.Alarms.Add(new(0, a.Row - first, a.Fraction, Selected(a.Item) ? request : a.Item));
        return preview;
    }

    public EditorRequest Draft(int day, int row)
    {
        var slot = Calendar.Rows[row];
        var date = Start.AddDays(day).ToDateTime(TimeOnly.MinValue);
        var first = Layers[0];
        bool personal = slot.Number == null;
        return new(EditorMode.CREATE, personal ? EventKind.PERSONAL : EventKind.LESSON,
            date + slot.Start, date + slot.End, slot.Number, _semester?.Id, personal ? null : _draftOwner,
            personal ? _teacher : first.Teacher, personal ? null : first.Type);
    }
}
