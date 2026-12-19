using ISPU_Alarm.AppCore.Interfaces.DTO;

namespace ISPU_Alarm.AppCore.Interfaces.Services;

public interface IScheduleReferenceService
{
    Task<List<AcademicUnitDto>> GetAcademicUnitsAsync();
    Task<List<TeacherDto>> GetTeachersAsync();
    Task<List<TimeslotDto>> GetTimeslotsAsync();
    Task<List<WeekDayDto>> GetWeekDaysAsync();
    Task<List<LessonTypeDto>> GetLessonTypesAsync();
    Task<List<SubjectDto>> GetSubjectsAsync();
    Task<List<ClassroomDto>> GetClassroomsAsync();
}
