namespace ISPU_Alarm.AppCore.Helpers;

public static class QuestionnaireTime
{
    public static TimeSpan Shift(TimeSpan time, int minutes)
    {
        var ticks = (time + TimeSpan.FromMinutes(minutes)).Ticks % TimeSpan.TicksPerDay;
        return TimeSpan.FromTicks((ticks + TimeSpan.TicksPerDay) % TimeSpan.TicksPerDay);
    }

    public static short Between(TimeSpan start, TimeSpan end)
        => (short)Shift(end - start, 0).TotalMinutes;

    public static void RecalculateMorning(short[] durations, TimeSpan[] times)
    {
        times[1] = Shift(times[0], durations[0]);
        times[2] = Shift(times[1], durations[1] + durations[2]);
        times[4] = Shift(times[0], -durations[4]);
    }

    public static void SetDuration(short[] durations, TimeSpan[] times, int index, short value)
    {
        durations[index] = value;
        if (index is 0 or 1 or 2 or 4) RecalculateMorning(durations, times);
    }

    public static void SetTime(short[] durations, TimeSpan[] times, int index, TimeSpan value)
    {
        times[index] = value;
        switch (index)
        {
            case 0:
                RecalculateMorning(durations, times);
                break;
            case 1:
                durations[0] = Between(times[0], value);
                times[2] = Shift(value, durations[1] + durations[2]);
                break;
            case 2:
                var arrival = Shift(times[1], durations[1]);
                if (Shift(arrival, durations[2]) != value)
                    durations[2] = Between(arrival, value);
                break;
            case 4:
                durations[4] = Between(value, times[0]);
                break;
        }
    }

    public static bool IsClock(TimeSpan? value)
        => value.HasValue && value.Value >= TimeSpan.Zero && value.Value < TimeSpan.FromDays(1)
           && value.Value.Ticks % TimeSpan.TicksPerMinute == 0;
}
