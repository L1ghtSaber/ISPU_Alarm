using ISPU_Alarm.LayerBusinessLogic.Models;

namespace ISPU_Alarm.LayerBusinessLogic.Interfaces;

public interface ILessonRepository
{
    Task<List<Lesson>> GetLessonsAsync(int? academicUnitId = null, int? teacherId = null, short weekNumber = 1);
    Task AddAsync(Lesson lesson);
    Task UpdateAsync(Lesson lesson);
    Task<Lesson?> FindAsync(int id);
    Task DeleteAsync(int id);
}