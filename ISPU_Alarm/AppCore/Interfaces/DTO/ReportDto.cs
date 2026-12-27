using ISPU_Alarm.AppCore.Enums;

namespace ISPU_Alarm.AppCore.Interfaces.DTO;

public class ReportDto
{
    public ReportPeriod? Period { get; set; }
    public DateOnly From { get; set; }
    public DateOnly Through { get; set; }
    public int DayCount => From == default ? DaysLoad.Count : Through.DayNumber - From.DayNumber + 1;
    public int LessonDays => DaysLoad.Count(d => d.LessonCount > 0);
    public int FreeDays => DayCount - LessonDays;
    public double AverageLessonMinutes { get; set; }
    public double AveragePersonalMinutes { get; set; }
    public DateOnly? BusiestLessonDate { get; set; }
    public TimeSpan? AverageFirstLesson { get; set; }
    public TimeSpan? AverageLastLessonEnd { get; set; }
    public string? MostFrequentSubject { get; set; }
    public string? MostFrequentTeacher { get; set; }
    public string? MostFrequentGroup { get; set; }
    public int CancelledLessons { get; set; }
    public int ReplacedLessons { get; set; }
    public ReportDayDto? BusiestPersonalDay { get; set; }
    public string? MostFrequentEvent { get; set; }
    public int CancelledEvents { get; set; }
    public int ReplacedEvents { get; set; }
    public DiaryStatisticsDto Sleep { get; set; } = new();
    public DiaryStatisticsDto Homework { get; set; } = new();
    public AlarmReportDto Alarms { get; set; } = new();
    public IReadOnlyList<GameStatisticsDto> Games { get; set; } = [];

    public string? Role { get; set; }
    public string? TargetDisplay { get; set; }

    public short? SleepMinutes { get; set; }
    public short? TravelMinutes { get; set; }
    public short? GetReadyMinutes { get; set; }
    public short? ExtraBeforeLessonMinutes { get; set; }

    public int TotalLessons { get; set; }
    public double AverageLessonsPerDay { get; set; }

    public string? BusiestDayName { get; set; }
    public int BusiestDayLessons { get; set; }

    public int FreeMinutesPerDay { get; set; }

    public List<DayLoadDto> DaysLoad { get; set; } = new();

    public double? SleepHours => SleepMinutes.HasValue ? SleepMinutes.Value / 60.0 : null;
}