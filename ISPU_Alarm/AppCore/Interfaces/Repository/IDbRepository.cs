using ISPU_Alarm.AppCore.DomainModel;

namespace ISPU_Alarm.AppCore.Interfaces.Repository;

public interface IDbRepository : IAsyncDisposable
{
    ILessonRepository Lessons { get; }
    IRepository<UserEvent> UserEvents { get; }
    IRepository<Subject> Subjects { get; }
    IRepository<Teacher> Teachers { get; }
    IRepository<Classroom> Classrooms { get; }
    IRepository<AcademicUnit> AcademicUnits { get; }
    IRepository<Timeslot> Timeslots { get; }
    IRepository<WeekDay> WeekDays { get; }
    IRepository<LessonType> LessonTypes { get; }
    IRepository<Questionnaire> Questionnaires { get; }

    Task<int> SaveAsync();
}
