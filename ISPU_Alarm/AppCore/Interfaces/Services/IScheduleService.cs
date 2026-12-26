using ISPU_Alarm.AppCore.Interfaces.DTO;

namespace ISPU_Alarm.AppCore.Interfaces.Services;

public interface IScheduleService
{
    Task<CalendarDto> GetCalendarAsync(DateOnly start, int days,
        SemesterDto? semester = null, IReadOnlyList<ScheduleDownloadDto>? sources = null,
        IReadOnlyList<ScheduleDownloadDto>? mine = null);
    Task<ScheduleViewDto> GetScheduleViewAsync();
    Task UpdateLastScheduleViewAsync(int? academicUnitId, int? teacherId);
    Task<List<SemesterDto>> GetSemestersAsync();

    Task<List<LessonDto>> GetLessonsAsync(int? academicUnitId = null, int? teacherId = null, short weekNumber = 1);

    Task<LessonDto> AddLessonAsync(LessonDto lesson);
    Task UpdateLessonAsync(LessonDto lesson);
    Task DeleteLessonAsync(int lessonId);
}
