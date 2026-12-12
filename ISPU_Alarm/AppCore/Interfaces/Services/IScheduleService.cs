using ISPU_Alarm.AppCore.Interfaces.DTO;

namespace ISPU_Alarm.AppCore.Interfaces.Services;

public interface IScheduleService
{
    Task<string> ImportScheduleAsync(IProgress<string> progress);

    Task<List<AcademicUnitDto>> GetAcademicUnitsAsync();
    Task<List<TeacherDto>> GetTeachersAsync();
    Task<List<TimeslotDto>> GetTimeslotsAsync();
    Task<List<WeekDayDto>> GetWeekDaysAsync();
    Task<List<LessonTypeDto>> GetLessonTypesAsync();
    Task<List<SubjectDto>> GetSubjectsAsync();
    Task<List<ClassroomDto>> GetClassroomsAsync();

    Task<List<LessonDto>> GetLessonsAsync(int? academicUnitId = null, int? teacherId = null, short weekNumber = 1);

    Task<LessonDto> AddLessonAsync(LessonDto lesson);
    Task UpdateLessonAsync(LessonDto lesson);
    Task DeleteLessonAsync(int lessonId);
}
