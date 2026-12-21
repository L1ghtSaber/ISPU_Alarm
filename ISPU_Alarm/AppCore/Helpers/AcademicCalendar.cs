using ISPU_Alarm.AppCore.Interfaces.DTO;

namespace ISPU_Alarm.AppCore.Helpers;

public static class AcademicCalendar
{
    public static DateOnly Monday(DateOnly day) => day.AddDays(-(((int)day.DayOfWeek + 6) % 7));

    public static int Week(DateOnly date, DateOnly start, int first)
        => 1 + ((first - 1 + (Monday(date).DayNumber - Monday(start).DayNumber) / 7) & 1);

    public static bool Includes(SemesterDto semester, SchedulePeriodDto? period, ScheduleSlotDto slot, DateOnly date)
    {
        if (slot.IsContinuation || date < semester.StartsOn || date >= semester.EndsBefore ||
            date < period?.Start || date > period?.End) return false;
        if (slot.Date.HasValue) return date == slot.Date;
        return slot.Day == ((int)date.DayOfWeek + 6) % 7 + 1 &&
            slot.Week == Week(date, period?.Start ?? semester.StartsOn, period?.FirstAcademicWeek ?? 1);
    }
}
