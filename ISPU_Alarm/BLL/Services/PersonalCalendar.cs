using System.Globalization;
using ISPU_Alarm.AppCore.Helpers;
using ISPU_Alarm.AppCore.DomainModel;
using ISPU_Alarm.AppCore.Interfaces.DTO;
using ISPU_Alarm.AppCore.Enums;

namespace ISPU_Alarm.BLL.Services;

internal static class PersonalCalendar
{
    private static DateOnly Date(string value) =>
        DateOnly.ParseExact(value, "yyyy-MM-dd", CultureInfo.InvariantCulture);

    private static DateTime Time(string value) =>
        DateTime.ParseExact(value, "yyyy-MM-dd HH:mm:ss", CultureInfo.InvariantCulture);

    private static bool Paused(IEnumerable<EventPause> pauses, DateTime start)
    {
        var day = DateOnly.FromDateTime(start);
        return pauses.Any(p => Date(p.FromDate) <= day && day <= Date(p.ThroughDate));
    }

    private static string? ExceptionAt(UserEvent item, DateTime start)
        => item.Exceptions.FirstOrDefault(e => Time(e.OriginalStart) == start)?.Action;

    internal static (bool Cancelled, bool Replaced) Change(UserEvent item, DateTime start)
    {
        var action = ExceptionAt(item, start);
        return action == "replace" ? (false, true) : (action == "skip" || Paused(item.Pauses, start), false);
    }

    private static IEnumerable<(DateTime Start, DateTime End, bool Cancelled)> Read(
        UserEvent item, DateTime from, DateTime until)
    {
        foreach (var occurrence in Occurrences(item, from, until))
            if (!occurrence.Replaced)
                yield return (occurrence.Start, occurrence.End, occurrence.Cancelled);
    }

    internal static IEnumerable<(DateTime Start, DateTime End, bool Cancelled, bool Replaced)> Occurrences(
        UserEvent item, DateTime from, DateTime until)
    {
        if (!item.Enabled || item.Timing is not { } timing) yield break;
        var zone = timing.TimeZone == "local"
            ? TimeZoneInfo.Local
            : TimeZoneInfo.FindSystemTimeZoneById(timing.TimeZone);

        DateTime Local(DateTime value) => zone.Equals(TimeZoneInfo.Local)
            ? value
            : TimeZoneInfo.ConvertTime(value, zone, TimeZoneInfo.Local);

        foreach (var (start, end) in Intervals(timing, from, until))
        {
            var a = Local(start);
            var b = item.Kind == EventKind.ALARM ? a : Local(end);
            if (a < until && (item.Kind == EventKind.ALARM ? a >= from : b > from && b > a))
            {
                var change = Change(item, start);
                yield return (a, b, change.Cancelled, change.Replaced);
            }
        }
    }

    internal static CalendarDto Build(List<CalendarRowDto> rows, List<UserEvent> events,
        List<AlarmRuleDto> rules, List<EventPause> pauses, DateTime from, DateTime until,
        SemesterDto? semester, IReadOnlyList<ScheduleDownloadDto> sources, IReadOnlyList<ScheduleDownloadDto> mine)
    {
        var byId = events.ToDictionary(e => e.Id);
        var personal = new List<PersonalOccurrenceDto>();

        foreach (var item in events.Where(e => e.Kind == EventKind.PERSONAL))
        foreach (var occurrence in Read(item, from, until))
            personal.Add(new(item.Id, item.Title, item.Description, occurrence.Start,
                occurrence.End, occurrence.Cancelled));

        var calendar = new CalendarDto(rows, personal)
        {
            Alarms = GetAlarms(byId, rules, pauses, from, until, semester, sources, mine)
        };

        if (events.Any(e => e.Kind == EventKind.LESSON))
            foreach (var lesson in Lessons(byId, semester, sources, from, until, true))
            {
                if (lesson.Replaced) calendar.Replaced.Add((lesson.Id, lesson.Start));
                else if (lesson.Cancelled) calendar.Cancelled.Add((lesson.Id, lesson.Start));
            }

        return calendar;
    }

    private static IEnumerable<(int Id, DateTime Start, bool Cancelled, bool Replaced)> Lessons(
        IReadOnlyDictionary<int, UserEvent> byId, SemesterDto? semester,
        IReadOnlyList<ScheduleDownloadDto> schedules, DateTime lower, DateTime upper,
        bool changesOnly = false, int? anchorId = null)
    {
        if (semester == null) yield break;
        var seen = new HashSet<(int, DateTime)>();

        foreach (var source in schedules)
        foreach (var page in source.Pages)
        foreach (var slot in page.Slots ?? [])
        foreach (var lesson in slot.Lessons)
        {
            if (lesson.LessonId is not int id || slot.Number is < 1 or > 7 || slot.IsContinuation ||
                anchorId.HasValue && anchorId != id) continue;

            byId.TryGetValue(id, out var item);
            if (changesOnly && item == null) continue;

            for (var day = lower.Date; day < upper && day < DateTime.MaxValue.Date; day = day.AddDays(1))
            {
                var start = day + slot.StartTime;
                if (start < lower || start >= upper ||
                    !AcademicCalendar.Includes(semester, page.Period, slot, DateOnly.FromDateTime(day)) ||
                    !seen.Add((id, start))) continue;

                var change = item == null ? (Cancelled: false, Replaced: false) : Change(item, start);
                if (!changesOnly && change.Replaced) continue;

                yield return (id, start, change.Cancelled, change.Replaced);
            }
        }
    }

    internal static List<AlarmOccurrenceDto> GetAlarms(
        IReadOnlyDictionary<int, UserEvent> byId, List<AlarmRuleDto> rules,
        List<EventPause> pauses, DateTime from, DateTime until,
        SemesterDto? semester, IReadOnlyList<ScheduleDownloadDto> sources,
        IReadOnlyList<ScheduleDownloadDto> mine, bool forReport = false)
    {
        var alarms = new List<AlarmOccurrenceDto>();
        var seenAlarms = new HashSet<(int, DateTime)>();

        foreach (var rule in rules)
        {
            if (!byId.TryGetValue(rule.Id, out var alarm) || alarm.Kind != EventKind.ALARM) continue;

            void Add(DateTime start, bool cancelled)
            {
                if (start < from || start >= until || !seenAlarms.Add((alarm.Id, start))) return;
                if (rule.Mode != "standalone")
                {
                    var action = ExceptionAt(alarm, start);
                    if (action == "replace") return;
                    cancelled |= action == "skip" || Paused(alarm.Pauses, start);
                }

                alarms.Add(new(alarm.Id, alarm.Title, start, cancelled || Paused(pauses, start)));
            }

            if (rule.Mode == "standalone")
            {
                foreach (var occurrence in Read(alarm, from, until))
                    Add(occurrence.Start, occurrence.Cancelled);
                continue;
            }

            bool Allowed(DateTime day)
                => (rule.FromDate == null || DateOnly.FromDateTime(day) >= Date(rule.FromDate))
                   && (rule.ThroughDate == null || DateOnly.FromDateTime(day) <= Date(rule.ThroughDate))
                   && ((rule.DaysOfWeek ?? 127) & (1 << (((int)day.DayOfWeek + 6) % 7))) != 0;

            if (rule.Mode == "first_lesson" && (semester == null || semester.Id != rule.SemesterId ||
                                                !forReport && !semester.CanDownload ||
                                                rule.UseQuestionnaire && rule.ProfileMinutes == null)) continue;

            // сдвигаем окно поиска основания, чтобы не потерять звонок на границе периода
            var offset = TimeSpan.FromMinutes(rule.UseQuestionnaire
                ? rule.ProfileMinutes.GetValueOrDefault()
                : rule.OffsetMinutes);

            if (from.Ticks - offset.Ticks < 0 || until.Ticks - offset.Ticks > DateTime.MaxValue.Ticks) continue;

            var lower = from - offset;
            var upper = until - offset;

            if (rule.Mode is "wake_up" or "homework")
            {
                if (rule.ProfileMinutes is not int minutes) continue;
                for (var day = lower.Date; day < upper && day < DateTime.MaxValue.Date; day = day.AddDays(1))
                {
                    var time = day.AddMinutes(minutes);
                    if (time >= lower && time < upper && Allowed(day)) Add(time + offset, false);
                }
            }
            else if (rule.Mode == "event" && rule.AnchorEventId is int id)
            {
                if (byId.TryGetValue(id, out var anchor) && anchor.Kind == EventKind.PERSONAL)
                {
                    foreach (var occurrence in Read(anchor, lower, upper))
                        if (occurrence.Start >= lower && Allowed(occurrence.Start))
                            Add(occurrence.Start + offset, occurrence.Cancelled);
                }
                else
                    foreach (var lesson in Lessons(byId, semester, sources, lower, upper, anchorId: id))
                        if (Allowed(lesson.Start))
                            Add(lesson.Start + offset, lesson.Cancelled);
            }
            else if (rule.Mode == "first_lesson")
            {
                // выбираем первую пару за весь день до фильтрации по времени звонка
                foreach (var group in Lessons(byId, semester, mine, lower.Date, upper)
                             .Where(l => !l.Cancelled && Allowed(l.Start)).GroupBy(l => l.Start.Date))
                {
                    var first = group.OrderBy(l => l.Start).First();
                    if (first.Start >= lower) Add(first.Start + offset, first.Cancelled);
                }
            }
        }

        alarms.Sort((a, b) => a.Start.CompareTo(b.Start));
        return alarms;
    }

    private static IEnumerable<(DateTime, DateTime)> Intervals(EventTiming timing, DateTime from, DateTime until)
    {
        if (!timing.IsRecurring)
        {
            var start = Time(timing.OneTimeStart!);
            yield return (start, timing.OneTimeEnd == null ? start.AddMinutes(1) : Time(timing.OneTimeEnd));
            yield break;
        }

        var first = Date(timing.RecStartDate!);
        int step = timing.RecInterval.GetValueOrDefault();
        if (step < 1) yield break;
        int offset = timing.EndDayOffset ?? 0;
        int last = Math.Min(DateOnly.FromDateTime(until).DayNumber + 2,
            timing.RecUntilDate == null ? DateOnly.MaxValue.DayNumber : Date(timing.RecUntilDate).DayNumber);
        // оставляем запас на перевод часового пояса и переход через полночь
        int lower = Math.Max(first.DayNumber, DateOnly.FromDateTime(from).DayNumber - 2 - offset);
        for (int n = lower; n <= last; n++)
        {
            var day = DateOnly.FromDayNumber(n);
            int delta = n - first.DayNumber;
            int weekday = ((int)day.DayOfWeek + 6) % 7;
            bool occurs = timing.RecFrequency switch
            {
                "daily" => delta % step == 0,
                "weekly" => (delta + ((int)first.DayOfWeek + 6) % 7) / 7 % step == 0 &&
                            (timing.DaysOfWeek.GetValueOrDefault() & (1 << weekday)) != 0,
                "monthly" => day.Day == first.Day &&
                             ((day.Year - first.Year) * 12 + day.Month - first.Month) % step == 0,
                "yearly" => day.Day == first.Day && day.Month == first.Month && (day.Year - first.Year) % step == 0,
                _ => false
            };
            if (!occurs) continue;
            var midnight = day.ToDateTime(TimeOnly.MinValue);
            var start = midnight.AddMinutes(timing.RecStartTime!.Value);
            yield return (start, timing.RecEndTime is int end
                ? midnight.AddDays(offset).AddMinutes(end)
                : start.AddMinutes(1));
        }
    }
}