using ISPU_Alarm.AppCore.Interfaces.DTO;

namespace ISPU_Alarm.AppCore.Interfaces.Repository;

public interface IStatisticsRepository
{
    Task<List<ReportLessonDto>> GetReportLessonsAsync(LessonOwnerDto owner, int[] semesterIds, CancellationToken token);
    Task<List<SleepRecordDto>> GetSleepAsync(DateOnly from, DateOnly through, CancellationToken token);
    Task<List<HomeworkRecordDto>> GetHomeworkAsync(DateOnly from, DateOnly through, CancellationToken token);
    Task<List<ReportAlarmDto>> GetSessionsAsync(DateOnly from, DateOnly through, CancellationToken token);
    Task<List<GameStatisticsDto>> GetGameStatisticsAsync(DateOnly from, DateOnly through, CancellationToken token);
    Task<List<GameStatisticsDto>> GetGameStatisticsAsync();
    Task<List<AlarmStatisticsDto>> GetAlarmStatisticsAsync();
}
