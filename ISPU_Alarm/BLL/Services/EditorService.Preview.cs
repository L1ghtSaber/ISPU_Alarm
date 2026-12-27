using ISPU_Alarm.AppCore.Interfaces.Errors;
using Key = ISPU_Alarm.AppCore.Interfaces.DTO.EditorFieldKeys;
using Col = ISPU_Alarm.AppCore.Interfaces.DTO.EditorRowKeys;
using Opt = ISPU_Alarm.AppCore.Interfaces.DTO.EditorOptionCodes;
using ISPU_Alarm.AppCore.Enums;
using ISPU_Alarm.AppCore.Interfaces.DTO;
using ISPU_Alarm.AppCore.Helpers;
using System.Globalization;
using static ISPU_Alarm.AppCore.Helpers.EditorFormats;

namespace ISPU_Alarm.BLL.Services;

internal sealed partial class EditorService
{
    public List<EditorRow> Plan { get; private set; } = [];
    public int Found { get; private set; }
    public int Skipped { get; private set; }
    private static string Today => DateTime.Today.ToString("dd.MM.yyyy");
    private static DateTime Date(string value) => DateTime.TryParseExact(value, "dd.MM.yyyy",
        CultureInfo.InvariantCulture, DateTimeStyles.None, out var date) ? date : throw new AppErrorException(AppErrorCode.INVALID_DATE);
    private static string Iso(DateTime date) => date.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture);
    private static string Stamp(DateTime date) => date.ToString("yyyy-MM-dd HH:mm:ss", CultureInfo.InvariantCulture);
    private static int Minutes(string text, int max = 1439)
    {
        var parts = text.Split(':');
        if (parts.Length != 2 || !int.TryParse(parts[0], out int h) || !int.TryParse(parts[1], out int m)
            || h < 0 || h > max / 60 || m is < 0 or > 59 || h * 60 + m > max)
            throw new AppErrorException(AppErrorCode.INVALID_TIME_OR_DURATION);
        return h * 60 + m;
    }

    private static int Duration(string start, string end) => (Minutes(end) - Minutes(start) + 1439) % 1440 + 1;
    private static string Required(string value, string field) => string.IsNullOrWhiteSpace(value)
        ? throw new AppErrorException(AppErrorCode.REQUIRED_FIELD, field) : value.Trim();

    public IEnumerable<EditorRow> Related(EditorEntity entity, EditorRow r)
    {
        string field = entity switch { EditorEntity.TEACHER => Key.Teachers, EditorEntity.ROOM => Key.Rooms, EditorEntity.GROUP => Key.Groups, _ => Key.Subject };
        return Rows(EditorEntity.LESSON).Where(l => l.List(field).Contains(r[Key.Title]));
    }

    private static readonly string[] ExactFields = [Key.Role, Key.ScheduleType, Key.Week, Key.Recognition,
        Key.Status, Key.Activity, Key.Method, Key.Alarm, Key.Game, Key.Purpose, Key.Outcome, Key.Occurrence,
        Key.Frequency, Key.Type, Key.Sound, Key.Vibration, Key.MiniGame, Key.RepeatSignal];
    private static readonly string[] LessonLists = [Key.Groups, Key.Teachers, Key.Rooms, Key.Types];

    private Func<EditorRow, bool> PrepareFilter()
    {
        var filter = new EditorRow();
        foreach (var (key, value) in _state.Current.Values)
        {
            if (!key.StartsWith(Key.Filter, StringComparison.Ordinal)) continue;
            var field = key[Key.Filter.Length..];
            if (value == Opt.Any && field is Key.FirstPair or Key.LastPair ||
                value == Opt.Both && field == Key.Week ||
                value == Opt.All && (field is Key.Semester or Key.Course or Key.Usage or Key.UnitKind ||
                    ExactFields.Contains(field))) continue;
            filter[field] = value;
        }
        var days = filter.List(Key.Days);
        var owner = Key.OwnerPrefix + _state.Get(Key.Filter + Key.Role, Opt.All);
        var course = filter.Get(Key.Course) + "-";
        var semester = Semester(filter.Get(Key.Semester))?.Id;
        bool cancelled = _state.Entity is EditorEntity.ALARM or EditorEntity.PERSONAL or EditorEntity.LESSON &&
            filter.Get(Key.Status) == Opt.Cancelled;
        var lists = LessonLists.Where(k => filter.Get(k) != "")
            .Select(k => (Key: k == Key.Types ? Key.Type : k, Values: filter.List(k))).ToArray();

        string F(string key) => filter.Get(key);
        return Matches;

        bool Matches(EditorRow r)
        {
            bool Has(string value, string key) => value.Contains(F(key), StringComparison.OrdinalIgnoreCase);
            bool Exact(string key)
            {
                string expected = F(key);
                return expected == "" || r.Get(key) == expected;
            }
            bool Range(string fromKey, string toKey, string field, int max = 1439)
            {
                string low = F(fromKey), high = F(toKey);
                if (low == "" && high == "") return true;
                if (r.Get(field) == "") return false;
                int n = Minutes(r[field], max);
                return (low == "" || n >= Minutes(low, max)) && (high == "" || n <= Minutes(high, max));
            }
            if (!Has(r.Get(Key.Title), Key.Title)) return false;
            if (_state.Entity is EditorEntity.TUNE or EditorEntity.TEACHER or EditorEntity.ROOM or EditorEntity.SUBJECT or EditorEntity.GROUP)
            {
                if (!Has(r.Get(Key.FullName), Key.FullName) || !Has(r.Get(Key.File), Key.File) || !Has(r.Get(Key.Path), Key.Path)
                    || !r[Key.Title].StartsWith(F(Key.Building), StringComparison.OrdinalIgnoreCase)) return false;
                if (_state.Entity == EditorEntity.GROUP && (!Exact(Key.UnitKind) || !Exact(Key.Course) || !Has(r[Key.Group], Key.Group) || !Has(r.Get(Key.Subgroup), Key.Subgroup))) return false;
                var related = Related(_state.Entity, r);
                bool used = _state.Entity == EditorEntity.TUNE ? r.Number(Col.Uses) > 0 : related.Any();
                if (F(Key.Usage) != "" && used != (F(Key.Usage) == Opt.Used)) return false;
                if (_state.Entity is EditorEntity.TEACHER or EditorEntity.SUBJECT or EditorEntity.ROOM && (F(Key.Subject) + F(Key.Group) + F(Key.Teacher) + F(Key.Course) + F(Key.Type)).Length > 0)
                    return related.Any(l => Has(l[Key.Subject], Key.Subject) && Has(l[Key.Groups], Key.Group) &&
                        Has(l[Key.Teachers], Key.Teacher) && (F(Key.Type) == "" || F(Key.Type) == l[Key.Type]) &&
                        (F(Key.Course) == "" || l.List(Key.Groups).Any(g => g.StartsWith(course))));
                return true;
            }
            foreach (var k in ExactFields)
                if (!(cancelled && k == Key.Status) && !Exact(k)) return false;
            if (F(Key.Semester) != "" && semester != r.Number(_state.Entity == EditorEntity.LESSON ? Col.Term : Col.SemesterId)) return false;
            if (_state.Entity == EditorEntity.DOWNLOAD && (!Exact(Key.Course) || !Has(r[Key.Title], owner))) return false;
            var lower = F(Key.From) == "" ? DateTime.MinValue : Date(F(Key.From));
            var upper = F(Key.Through) == "" ? DateTime.MaxValue.Date : Date(F(Key.Through));
            if (lower > upper) throw new AppErrorException(AppErrorCode.INVALID_PERIOD_BOUNDS);
            if (cancelled)
            {
                bool paused = r.List(Key.Pauses).Any(id => Date(r[Key.Pauses + "/" + id + "/" + Key.From]) <= upper && Date(r[Key.Pauses + "/" + id + "/" + Key.Through]) >= lower);
                bool skipped = r.List(Key.Exceptions).Any(id => r.Get(Key.Exceptions + "/" + id + "/" + Key.Action) != Opt.Replace &&
                    Date(r[Key.Exceptions + "/" + id + "/" + Key.Occurrence]) >= lower && Date(r[Key.Exceptions + "/" + id + "/" + Key.Occurrence]) <= upper);
                if (!paused && !skipped) return false;
            }
            if (_state.Entity == EditorEntity.LESSON)
            {
                if (!Has(r[Key.Subject], Key.Subject) || F(Key.Course) != "" && !r.List(Key.Groups).Any(g => g.StartsWith(course))) return false;
                foreach (var list in lists)
                    if (!list.Values.Intersect(r.List(list.Key)).Any()) return false;
                if (days.Length > 0 && !days.Contains(r[Key.Day])) return false;
                int pair = r.Number(Col.TimeslotId) - 1;
                if (pair < Array.IndexOf(Pairs, F(Key.FirstPair)) || F(Key.LastPair) != "" && pair > Array.IndexOf(Pairs, F(Key.LastPair))) return false;
                if (F(Key.From) + F(Key.Through) == "") return true;
                var term = Semester(r.Get(Key.Semester));
                if (term == null) return false;
                for (var d = term.StartsOn; d < term.EndsBefore; d = d.AddDays(1))
                    if (d.ToDateTime(default) >= lower && d.ToDateTime(default) <= upper && Occurs(r, d.ToDateTime(default), cancelled)) return true;
                return false;
            }
            if (_state.Entity == EditorEntity.ALARM && AlarmModeCodes.Parse(r.Get(Col.Mode)) is AlarmMode.EVENT or AlarmMode.FIRST_LESSON)
            {
                if (days.Length > 0 && r.Get(Key.Days) != "" && !days.Intersect(r.List(Key.Days)).Any()) return false;
                if (r.ContainsKey(Col.FromDate) && Date(DateText(r[Col.FromDate])) > upper ||
                    r.ContainsKey(Col.ThroughDate) && Date(DateText(r[Col.ThroughDate])) < lower) return false;
            }
            else if (r.Get(Key.Date) != "")
            {
                var date = Date(r[Key.Date]);
                if (date > upper || (r.ContainsKey(Col.RecUntilDate) ? Date(DateText(r[Col.RecUntilDate])) :
                    r.ContainsKey(Col.ThroughDate) ? Date(DateText(r[Col.ThroughDate])) : r[Key.Date] != "" && r.Get(Key.Event) == Opt.Recurring ? DateTime.MaxValue : date) < lower) return false;
                if (days.Length > 0 && !(r.Get(Key.Days) != "" ? days.Intersect(r.List(Key.Days)).Any() : days.Contains(Days[((int)date.DayOfWeek + 6) % 7]))) return false;
            }
            else if (lower != DateTime.MinValue || upper != DateTime.MaxValue.Date || days.Length > 0) return false;
            if (_state.Entity == EditorEntity.GAME)
            {
                if (F(Key.ScoreFrom) != "" && (!r.ContainsKey(Col.Score) || r.Number(Col.Score) < int.Parse(F(Key.ScoreFrom)))) return false;
                if (F(Key.ScoreTo) != "" && (!r.ContainsKey(Col.Score) || r.Number(Col.Score) > int.Parse(F(Key.ScoreTo)))) return false;
            }
            return Range(Key.StartFrom, Key.StartTo, _state.Entity == EditorEntity.ALARM ? Key.Time : Key.Start) && Range(Key.LaunchFrom, Key.LaunchTo, Key.Start) &&
                Range(Key.FinishFrom, Key.FinishTo, Key.End) && Range(Key.DurationFrom, Key.DurationTo, Key.Duration, _state.Entity == EditorEntity.GAME ? 9999999 : 1440);
        }
    }

    private bool Occurs(EditorRow r, DateTime day, bool includeCancelled = false)
    {
        if (r.Get(Col.Enabled) == "0" || r.Get(Col.Continuation) == "1") return false;
        if (!includeCancelled)
        {
            foreach (var id in r.List(Key.Pauses))
                if (Date(r.Get(Key.Pauses + "/" + id + "/" + Key.From, Today)) <= day &&
                    Date(r.Get(Key.Pauses + "/" + id + "/" + Key.Through, DateTime.Today.AddDays(6).ToString("dd.MM.yyyy"))) >= day) return false;
            if (r.List(Key.Exceptions).Any(id => Date(r.Get(Key.Exceptions + "/" + id + "/" + Key.Occurrence, Today)) == day)) return false;
        }
        if (r.Get(Col.Kind) == "lesson")
        {
            var term = Semester(r.Get(Key.Semester));
            if (term == null) return false;
            DateOnly? Read(string k) => r.ContainsKey(k) ? DateOnly.Parse(r[k], CultureInfo.InvariantCulture) : null;
            return AcademicCalendar.Includes(term, new("", Read(Col.StartDate), Read(Col.EndDate),
                r.ContainsKey(Col.FirstAcademicWeek) ? r.Number(Col.FirstAcademicWeek) : null),
                new(r.Number(Col.WeekNumber), r.Number(Col.WeekDayId), r.Number(Col.TimeslotId), "", "") { Date = Read(Col.OccurrenceDate) },
                DateOnly.FromDateTime(day));
        }
        if (r.Get(Key.Date) == "") return false;
        var first = Date(r[Key.Date]);
        if (day < first || r.ContainsKey(Key.LastDate) && day > Date(r[Key.LastDate])) return false;
        int step = Math.Max(1, r.Number(Key.Interval)), delta = (day - first).Days;
        return r.Get(Col.RecFrequency) switch
        {
            "daily" => delta % step == 0,
            "weekly" => (delta + ((int)first.DayOfWeek + 6) % 7) / 7 % step == 0 && r.List(Key.Days).Contains(Days[((int)day.DayOfWeek + 6) % 7]),
            "monthly" => day.Day == first.Day && ((day.Year - first.Year) * 12 + day.Month - first.Month) % step == 0,
            "yearly" => day.Day == first.Day && day.Month == first.Month && (day.Year - first.Year) % step == 0,
            _ => first == day
        };
    }

    private IEnumerable<EditorRow> Mine()
    {
        int? term = Semester("")?.Id;
        var lessons = Rows(EditorEntity.LESSON).Where(r => r.Number(Col.Term) == term);
        if (Profile.ContainsKey(Col.TeacherId))
        {
            int id = Profile.Number(Col.TeacherId);
            var teacher = Rows(EditorEntity.TEACHER).FirstOrDefault(t => t.Id == id);
            if (teacher == null) return [];
            return lessons.Where(r => r.List(Key.Teachers).Contains(teacher[Col.Name]));
        }
        int unit = Profile.Number(Col.AcademicUnitId);
        var group = Rows(EditorEntity.GROUP).FirstOrDefault(g => g.Id == unit);
        if (group == null) return [];
        string name = group[Col.StudyYear] + "-" + group[Col.Name];
        return lessons.Where(r => r.List(Key.Groups).Any(n => n == group[Col.FullName] || n == name));
    }

    private EditorRow[] _mine = [];
    private readonly Dictionary<DateTime, DateTime?> _first = [];
    public bool Own => _mine.Length > 0;
    private static int Start(EditorRow r) => r.ContainsKey(Col.StartsAt) ? r.Number(Col.StartsAt) :
        Minutes(r.Get(Col.Kind) == "lesson" ? r[Key.Pair].Substring(3, 5) : r[Key.Start]);
    public DateTime? First(DateTime day)
    {
        if (_first.TryGetValue(day, out var cached)) return cached;
        int? time = _mine.Where(r => Occurs(r, day)).Select(r => (int?)Start(r)).Min();
        return _first[day] = time.HasValue ? day.AddMinutes(time.Value) : null;
    }

    public DateTime? FirstPersonalDate()
    {
        var first = DateOnly.FromDateTime(Date(_state.Get(Key.Date, Today)));
        var last = _state.Get(Key.EndRule) == Opt.Until
            ? DateOnly.FromDateTime(Date(_state.Get(Key.LastDate, DateTime.Today.AddDays(6).ToString("dd.MM.yyyy"))))
            : DateOnly.MaxValue;
        int step = int.Parse(_state.Get(Key.Interval, "1"));
        if (step < 1) throw new AppErrorException(AppErrorCode.INVALID_INTERVAL);
        string frequency = _state.Get(Key.Frequency, Opt.Weekly);
        int mask = frequency == Opt.Weekly ? Mask(Values) : 0;
        if (frequency == Opt.Weekly && mask == 0) return null;

        int Day(string key, string fallback) => DateOnly.FromDateTime(Date(_state.Get(key, fallback))).DayNumber;
        var pauses = _state.Items(Key.Pauses).Select(id => (
            From: Day(Key.Pauses + "/" + id + "/" + Key.From, Today),
            To: Day(Key.Pauses + "/" + id + "/" + Key.Through, DateTime.Today.AddDays(6).ToString("dd.MM.yyyy")))).ToArray();
        var exceptions = _state.Items(Key.Exceptions).Select(id => Day(Key.Exceptions + "/" + id + "/" + Key.Occurrence, Today)).ToHashSet();

        // границы недель и шаг отсчитываются от исходной даты, в том числе после паузы
        long monday = AcademicCalendar.Monday(first).DayNumber;
        for (long n = first.DayNumber; n <= last.DayNumber; n++)
        {
            if (frequency == Opt.Weekly)
            {
                long week = (n - monday) / 7;
                long skip = week % step;
                if (skip != 0)
                {
                    n = monday + (week + step - skip) * 7 - 1;
                    continue;
                }
                if ((mask & (1 << (int)((n - monday) % 7))) == 0) continue;
            }
            else if (frequency == Opt.Daily)
            {
                long delta = n - first.DayNumber;
                n += (step - delta % step) % step;
                if (n > last.DayNumber) break;
            }
            else
            {
                var day = DateOnly.FromDayNumber((int)n);
                int months = (day.Year - first.Year) * 12 + day.Month - first.Month;
                long interval = frequency == Opt.Monthly ? step : 12L * step;
                if (months % interval != 0 || day.Day > first.Day ||
                    first.Day > DateTime.DaysInMonth(day.Year, day.Month))
                {
                    long next = months + interval - months % interval;
                    if (next > (9999 - first.Year) * 12 + 12 - first.Month) break;
                    n = first.AddMonths((int)next).DayNumber - 1;
                    continue;
                }
                n += first.Day - day.Day;
                if (n > last.DayNumber) break;
            }
            if (exceptions.Contains((int)n)) continue;
            int through = -1;
            foreach (var pause in pauses)
                if (pause.From <= n && n <= pause.To) through = Math.Max(through, pause.To);
            if (through < 0) return DateOnly.FromDayNumber((int)n).ToDateTime(TimeOnly.MinValue);
            n = through;
        }
        return null;
    }

    public DateTime? Next(EditorRow r)
    {
        var kind = AlarmModeCodes.FromDraft(r.Get(Key.Type, Opt.Standalone));
        var anchor = kind == AlarmMode.EVENT
            ? Rows(EditorState.AnchorEntity(r)).FirstOrDefault(x => x[Col.Label] == r.Get(Key.Anchor))
            : null;
        int shift = kind == AlarmMode.FIRST_LESSON ? r.Get(Key.Calculation) == Opt.Manual ? -Minutes(r.Get(Key.Offset, "01:40")) : -Advance :
            kind == AlarmMode.EVENT && r.Get(Key.Moment) != Opt.At ? Minutes(r.Get(Key.Offset, "00:15")) * (r.Get(Key.Moment) == Opt.After ? 1 : -1) : 0;
        if (kind is AlarmMode.WAKE_UP or AlarmMode.HOMEWORK) shift = r.Number(Col.OffsetMinutes);
        if (kind == AlarmMode.EVENT && anchor == null || kind == AlarmMode.FIRST_LESSON && !Own) return null;
        if (kind == AlarmMode.STANDALONE)
        {
            var date = Date(r.Get(Key.Date, Today));
            if (r.Get(Key.Event) != Opt.Recurring) return date.AddMinutes(Minutes(r.Get(Key.Time, "07:00")));
            r[Key.Date] = date.ToString("dd.MM.yyyy");
            r[Col.RecFrequency] = Codes[Array.IndexOf(Frequency, r.Get(Key.Frequency, Opt.Weekly))];
        }
        for (int i = -1; i < 370; i++)
        {
            var day = DateTime.Today.AddDays(i);
            if (kind != AlarmMode.STANDALONE && (r.ContainsKey(Col.FromDate) && day < Date(DateText(r[Col.FromDate])) ||
                r.ContainsKey(Col.ThroughDate) && day > Date(DateText(r[Col.ThroughDate])) ||
                r.Number(Col.DaysOfWeek) != 0 && (r.Number(Col.DaysOfWeek) & 1 << (((int)day.DayOfWeek + 6) % 7)) == 0)) continue;
            DateTime? basis = kind switch
            {
                AlarmMode.STANDALONE => Occurs(r, day) ? day.AddMinutes(Minutes(r.Get(Key.Time, "07:00"))) : null,
                AlarmMode.FIRST_LESSON => First(day),
                AlarmMode.EVENT => anchor != null && Occurs(anchor, day) ? day.AddMinutes(Start(anchor)) : null,
                _ => day.AddMinutes(Profile.Number(kind == AlarmMode.WAKE_UP ? Col.WakeUpTime : Col.StartHomeworkTime))
            };
            if (basis?.AddMinutes(shift) >= DateTime.Now) return basis.Value.AddMinutes(shift);
        }
        return null;
    }

    public void Build(string[] fields)
    {
        Plan = [];
        Found = Skipped = 0;
        if (_state.Adding)
        {
            if (_state.Entity == EditorEntity.TUNE)
            {
                foreach (var id in _state.Items(Key.Files))
                    Plan.Add(new() { [Key.Title] = Required(_state.Single ? _state.Get(Key.Title) : _state.Get(Key.FileTitle + id), Key.Title), [Col.FileName] = _state.Get(Key.FilePath + id), [Col.Path] = id });
            }
            else if (_state.Mode == EditorScope.GENERATE) GenerateRows();
            else if (_state.Entity == EditorEntity.LESSON && _state.Get(Key.Pairs) == Opt.Multiple)
            {
                for (int i = Math.Max(0, Array.IndexOf(Pairs, _state.Get(Key.FirstPair))); i <= Array.IndexOf(Pairs, _state.Get(Key.LastPair)); i++)
                    Plan.Add(new(_state.Current.Values) { [Key.Pair] = Pairs[i] });
            }
            else Plan.Add(Values);
            Found = Plan.Count;
            return;
        }
        IEnumerable<EditorRow> selected = Rows(_state.Entity);
        if (_state.Single)
        {
            int id = Values.Id;
            selected = selected.Where(r => r.Id == id && r[Col.Label] == _state.Get(_state.Entity == EditorEntity.DOWNLOAD ? Key.Download : Key.Record));
        }
        if (_state.Mode == EditorScope.FILTER) selected = selected.Where(PrepareFilter());
        if (_state.Entity == EditorEntity.GAME) selected = _state.Get(Key.Sort) switch
        {
            Opt.ByScore => selected.OrderByDescending(r => r.Number(Col.Score)),
            Opt.ByDuration => selected.OrderByDescending(r => r.Number(Col.Seconds)),
            _ => selected
        };
        foreach (var old in selected)
        {
            Found++;
            if (!_state.Changing) { Plan.Add(old); continue; }
            var row = new EditorRow(old);
            if (_state.Single)
            {
                foreach (var item in _state.Current.Values) row[item.Key] = item.Value;
                if (_state.Entity == EditorEntity.ALARM) row[Col.MelodyId] = _state.Get(Col.MelodyId);
                if (_state.Entity == EditorEntity.TUNE && _state.Items(Key.Files).Length == 0)
                {
                    row[Col.Path] = old[Col.Path];
                    row[Col.FileName] = old[Col.FileName];
                }
                if (_state.Entity == EditorEntity.TUNE && _state.Items(Key.Files).FirstOrDefault() is string file)
                {
                    row[Col.Path] = file;
                    row[Col.FileName] = _state.Get(Key.FilePath + file);
                }
            }
            else
            {
                foreach (var field in fields) Apply(row, field);
                if (fields.All(k => old.Get(k) == row.Get(k))) continue;
            }
            if (_state.Entity == EditorEntity.TUNE)
            {
                row[Key.Title] = Required(row.Get(Key.Title), Key.Title);
                if (row[Key.Title] == old[Key.Title] && row[Col.Path] == old[Col.Path]) continue;
            }
            Plan.Add(row);
        }
    }

    private void Apply(EditorRow row, string field)
    {
        var action = Opt.Parse(_state.Get(field + Key.ActionSuffix, Opt.Keep));
        if (action == EditorOption.KEEP) return;
        string value = _state.Get(field, field switch { Key.Pair => Pairs[0], Key.Week => Opt.FirstWeek, Key.Type => Types[0],
            Key.Activity or Key.Sound or Key.Vibration or Key.RepeatSignal or Key.MiniGame => Opt.Off, _ => "" });
        if (_state.Entity == EditorEntity.ALARM && field == Key.Time && AlarmModeCodes.Parse(row.Get(Col.Mode)) is AlarmMode.EVENT or AlarmMode.FIRST_LESSON)
        {
            if (action == EditorOption.SET) throw new AppErrorException(AppErrorCode.LINKED_ALARM_SHIFT_REQUIRED);
            int offset = row.Get(Key.Calculation) == Opt.ProfileOffset ? -Advance : row.Number(Col.OffsetMinutes);
            offset += (action == EditorOption.EARLIER ? -1 : 1) * Minutes(_state.Get(Key.Shift));
            if (Math.Abs(offset) >= 1440 || AlarmModeCodes.Parse(row.Get(Col.Mode)) == AlarmMode.FIRST_LESSON && offset > 0)
                throw new AppErrorException(AppErrorCode.INVALID_ALARM_OFFSET);
            row[Key.Calculation] = Opt.Manual;
            row[Key.Moment] = offset < 0 ? Opt.Before : offset > 0 ? Opt.After : Opt.At;
            row[Key.Offset] = TimeText(Math.Abs(offset));
            row[Key.Time] = row[Key.Moment] + " " + row[Key.Offset];
            return;
        }
        if (field == Key.Tune)
        {
            row[Col.MelodyId] = _state.Get(Col.MelodyId);
            row[Key.Tune] = SelectedTune ?? (row[Col.MelodyId] == "" ? StandardTune : RemovedTune);
            return;
        }
        if (_state.Entity == EditorEntity.TUNE)
        {
            string original = row[Key.Title];
            row[field] = action switch
            {
                EditorOption.PREFIX => Required(value, field) + original,
                EditorOption.SUFFIX => original + Required(value, field),
                EditorOption.REPLACE => original.Replace(Required(_state.Get(Key.Old), Key.Old), value),
                _ => value
            };
            return;
        }
        if (_state.Entity is EditorEntity.SLEEP or EditorEntity.HOMEWORK && field == Key.Start && row.Get(Key.Method) != Opt.Interval) return;
        if (field is Key.Groups or Key.Teachers or Key.Rooms)
        {
            var items = row.List(field);
            var next = _state.Items(field);
            value = action switch
            {
                EditorOption.ADD => string.Join("|", items.Union(next)),
                EditorOption.REMOVE => string.Join("|", items.Except(next)),
                EditorOption.REPLACE => string.Join("|", items.Select(x => x == _state.Get(field + Key.PreviousSuffix) ? value : x).Distinct()),
                _ => value
            };
        }
        if (action is EditorOption.EARLIER or EditorOption.LATER)
            value = TimeText((Minutes(row.Get(field)) + (action == EditorOption.EARLIER ? -1 : 1) * Minutes(_state.Get(Key.Shift)) + 1440) % 1440);
        row[field] = action == EditorOption.CLEAR ? "" : value;
        if (field == Key.Activity) row[Key.Enabled] = value;
        if (field == Key.RepeatSignal) row[Key.Repeat] = value;
        if (field is Key.Duration or Key.Start && row.Get(Key.Start) != "")
            row[Key.End] = TimeText((Minutes(row[Key.Start]) + Minutes(row.Get(Key.Duration), 1440)) % 1440);
    }

    private void GenerateRows()
    {
        var from = Date(_state.Get(Key.From, Today));
        var to = Date(_state.Get(Key.Through, DateTime.Today.AddDays(6).ToString("dd.MM.yyyy")));
        if (to < from) throw new AppErrorException(AppErrorCode.INVALID_PERIOD);
        var days = _state.Items(Key.Days);
        if (days.Length == 0) throw new AppErrorException(AppErrorCode.CHOOSE_WEEKDAYS);
        var source = Opt.Parse(_state.Get(Key.Source, Own ? Opt.Schedule : Opt.Profile));
        var diary = Rows(_state.Entity).ToLookup(r => r.Get(Key.Date));
        var rule = Values;
        rule[Key.Date] = from.ToString("dd.MM.yyyy");
        rule[Col.RecFrequency] = Codes[Array.IndexOf(Frequency, _state.Get(Key.Frequency, Opt.Weekly))];
        for (var date = from; date <= to; date = date.AddDays(1))
        {
            if (!days.Contains(Days[((int)date.DayOfWeek + 6) % 7])) continue;
            string day = date.ToString("dd.MM.yyyy");
            if (_state.Entity != EditorEntity.ALARM)
            {
                var existing = diary[day].ToArray();
                if (existing.Length > 0 && _state.Get(Key.Duplicates, Opt.Skip) == Opt.Skip) { Skipped++; continue; }
                var row = Values;
                row[Key.Date] = day;
                if (_state.Get(Key.FromProfile) == Opt.On)
                {
                    row[Key.Method] = Opt.Duration;
                    row[Key.Duration] = TimeText(Profile.Number(_state.Entity == EditorEntity.SLEEP ? Col.SleepMinutes : Col.HomeworkIntervalMinutes));
                }
                if (_state.Get(Key.Duplicates) == Opt.Replace) row[Col.Replace] = string.Join("|", existing.Select(x => x[Col.Id]));
                Plan.Add(row);
                continue;
            }
            void AddAlarm(DateTime start, string kind)
            {
                bool linked = source != EditorOption.MANUAL && _state.Get(Key.Alarms) != Opt.Independent;
                Plan.Add(new(_state.Current.Values) { [Key.Date] = start.ToString("dd.MM.yyyy"), [Key.Time] = start.ToString("HH:mm"),
                    [Key.Title] = source == EditorOption.MANUAL ? _state.Get(Key.Title, DefaultAlarmTitle) : kind == Opt.FirstLesson ? Opt.WakeUp : kind,
                    [Key.Type] = linked ? kind : Opt.Standalone, [Col.Basis] = Iso(date), [Key.Event] = Opt.Once });
            }
            if (source == EditorOption.PROFILE)
            {
                if (_state.Get(Key.Wake, Opt.On) == Opt.On) AddAlarm(date.AddMinutes(Profile.Number(Col.WakeUpTime)), Opt.WakeUp);
                if (_state.Get(Key.Homework) == Opt.On) AddAlarm(date.AddMinutes(Profile.Number(Col.StartHomeworkTime)), Opt.Homework);
            }
            else if (source == EditorOption.MANUAL)
            {
                if (Occurs(rule, date)) AddAlarm(date.AddMinutes(Minutes(_state.Get(Key.Time, "07:00"))), Opt.Standalone);
            }
            else if (First(date) is DateTime first) AddAlarm(first.AddMinutes(-Advance), Opt.FirstLesson);
            else Skipped++;
        }
    }
}
