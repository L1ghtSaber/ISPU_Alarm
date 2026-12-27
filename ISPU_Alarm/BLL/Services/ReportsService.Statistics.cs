using ISPU_Alarm.AppCore.Interfaces.DTO;

namespace ISPU_Alarm.BLL.Services;

public partial class ReportsService
{
    private readonly record struct Interval(DateTime Start, DateTime End);

    private readonly record struct Entry(DateOnly Day, DateTime? Start, DateTime? End, int Minutes);

    private static double Minutes(IEnumerable<Interval> intervals)
    {
        long ticks = 0;
        var end = DateTime.MinValue;
        foreach (var interval in intervals.OrderBy(i => i.Start))
        {
            if (interval.End <= end) continue;
            var start = interval.Start > end ? interval.Start : end;
            ticks += (interval.End - start).Ticks;
            end = interval.End;
        }

        return (double)ticks / TimeSpan.TicksPerMinute;
    }

    private static double? Percent(int part, int count) => count == 0 ? null : 100.0 * part / count;

    // у 23:50 и 00:10 среднее время приходится на полночь
    private static TimeSpan? MeanClock(IEnumerable<DateTime> values)
    {
        double x = 0, y = 0;
        foreach (var time in values)
        {
            var angle = Math.Tau * time.TimeOfDay.TotalDays;
            x += Math.Cos(angle);
            y += Math.Sin(angle);
        }

        if (Math.Abs(x) + Math.Abs(y) < 1e-10) return null;
        var minutes = (int)Math.Round(Math.Atan2(y, x) * 1440 / Math.Tau);
        return TimeSpan.FromMinutes((minutes + 1440) % 1440);
    }

    private static DiaryStatisticsDto Diary(IEnumerable<Entry> entries, int? plan, bool sleep)
    {
        var days = new List<ReportDayDto>();
        var starts = new List<DateTime>();
        var ends = new List<DateTime>();
        foreach (var group in entries.GroupBy(e => e.Day).OrderBy(g => g.Key))
        {
            var timed = group.Where(e => e.Start.HasValue && e.End.HasValue)
                .Select(e => new Interval(e.Start!.Value, e.End!.Value)).ToList();
            if (timed.Count > 0)
            {
                starts.Add(timed.Min(i => i.Start));
                ends.Add(timed.Max(i => i.End));
            }

            var total = Minutes(timed) + group.Where(e => !e.Start.HasValue).Sum(e => (double)e.Minutes);
            days.Add(new(group.Key, total));
        }

        return new()
        {
            RecordedDays = days.Count,
            PlannedMinutes = plan,
            AverageMinutes = days.Average(d => (double?)d.Minutes),
            Longest = days.MaxBy(d => d.Minutes),
            Shortest = days.MinBy(d => d.Minutes),
            AverageStart = MeanClock(starts),
            AverageEnd = MeanClock(ends),
            MetSleepGoalPercent =
                sleep && plan.HasValue ? Percent(days.Count(d => d.Minutes >= plan), days.Count) : null,
            ExceededHomeworkPercent =
                !sleep && plan.HasValue ? Percent(days.Count(d => d.Minutes > plan), days.Count) : null
        };
    }

    internal static AlarmReportDto Alarms(List<ReportAlarmDto> rows,
        List<AlarmOccurrenceDto> planned, List<AlarmRuleDto> rules, int dayCount)
    {
        var finished = rows.Where(r => r.Outcome is "dismissed" or "missed").ToList();
        var sessions = finished.DistinctBy(r => r.SessionId).ToList();
        var dismissed = sessions.Where(r => r.Outcome == "dismissed").ToList();
        var fired = sessions.Where(r => r.Fired).ToList();

        // установленные будильники без отменённых
        var active = planned.Where(a => !a.Cancelled)
            .DistinctBy(a => (a.Id, a.Start)).ToList();

        var wakeIds = rules.Where(r => r.Mode is "wake_up" or "first_lesson")
            .Select(r => r.Id).ToHashSet();

        var wakeGroups = active.Where(a => wakeIds.Contains(a.Id))
            .GroupBy(a => a.Start.Date);

        // одна сессия даёт игре не больше одного результата независимо от числа попыток
        var best = finished.Where(r => r.GameId.HasValue).GroupBy(r => r.GameId)
            .Select(g =>
            {
                var successes = g.Where(r => r.Outcome == "dismissed" && r.WonLastAttempt).ToList();
                return new
                {
                    Id = g.Key, Name = g.First().GameName, Count = g.Count(),
                    Rate = Percent(successes.Count, g.Count()),
                    Seconds = successes.Average(r => (double?)r.ElapsedSeconds)
                };
            })
            .Where(x => x.Rate > 0).OrderByDescending(x => x.Rate).ThenByDescending(x => x.Count)
            .ThenBy(x => x.Seconds).ThenBy(x => x.Id).FirstOrDefault();

        return new()
        {
            AverageAlarmsPerDay = dayCount > 0 ? (double)active.Count / dayCount : 0,
            AverageAlarmsPerWakeUp = wakeGroups.Average(g => (double?)g.Count()),
            Fired = rows.Where(r => r.Fired).Select(r => r.SessionId).Distinct().Count(),
            Missed = sessions.Count - dismissed.Count,
            Dismissed = dismissed.Count,
            DismissedPercent = Percent(dismissed.Count, sessions.Count),
            AverageDismissSeconds = dismissed.Average(r => (double?)r.ElapsedSeconds),
            AverageSnoozes = fired.Average(r => (double?)r.Snoozes),
            AverageAttempts = fired.Where(r => r.Attempts > 0).Average(r => (double?)r.Attempts),
            BestGameId = best?.Id, BestGameName = best?.Name, BestGamePercent = best?.Rate
        };
    }
}