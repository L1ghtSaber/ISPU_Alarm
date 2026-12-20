using ISPU_Alarm.AppCore.DomainModel;

namespace ISPU_Alarm.AppCore.Interfaces.Repository;

public interface ILessonRepository : IRepository<Lesson>
{
    Task<bool> IsImportedAsync(int lessonId);
    Task<List<Lesson>> GetLessonsAsync(
        int? academicUnitId = null,
        int? teacherId = null,
        short weekNumber = 1, int? semesterId = null);
}
