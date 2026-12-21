using System.Globalization;
using ISPU_Alarm.AppCore.DomainModel;
using ISPU_Alarm.AppCore.Interfaces.DTO;

namespace ISPU_Alarm.BLL.Services;

internal static class PersonalCalendar
{
    private static DateOnly Date(string value) => DateOnly.ParseExact(value, "yyyy-MM-dd", CultureInfo.InvariantCulture);
    private static DateTime Time(string value) => DateTime.ParseExact(value, "yyyy-MM-dd HH:mm:ss", CultureInfo.InvariantCulture);

    internal static IEnumerable<PersonalOccurrenceDto> Read(UserEvent item, DateTime from, DateTime until)
    {
        if (!item.Enabled || item.Kind != EventKind.PERSONAL || item.Timing is not { } timing) yield break;
        var zone = timing.TimeZone == "local" ? TimeZoneInfo.Local : TimeZoneInfo.FindSystemTimeZoneById(timing.TimeZone);
        DateTime Local(DateTime value) => zone.Equals(TimeZoneInfo.Local)
            ? value : TimeZoneInfo.ConvertTime(value, zone, TimeZoneInfo.Local);
        foreach (var (start, end) in Intervals(timing, from, until))
        {
            var date = DateOnly.FromDateTime(start);
            if (item.Pauses.Any(p => Date(p.FromDate) <= date && date <= Date(p.ThroughDate)) ||
                item.Exceptions.Any(e => Time(e.OriginalStart) == start)) continue;
            var a = Local(start);
            var b = Local(end);
            if (a < until && b > from && b > a) yield return new(item.Id, item.Title, item.Description, a, b);
        }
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
                "monthly" => day.Day == first.Day && ((day.Year - first.Year) * 12 + day.Month - first.Month) % step == 0,
                "yearly" => day.Day == first.Day && day.Month == first.Month && (day.Year - first.Year) % step == 0,
                _ => false
            };
            if (!occurs) continue;
            var midnight = day.ToDateTime(TimeOnly.MinValue);
            var start = midnight.AddMinutes(timing.RecStartTime!.Value);
            yield return (start, timing.RecEndTime is int end
                ? midnight.AddDays(offset).AddMinutes(end) : start.AddMinutes(1));
        }
    }
}
