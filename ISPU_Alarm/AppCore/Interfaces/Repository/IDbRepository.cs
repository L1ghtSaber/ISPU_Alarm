using ISPU_Alarm.AppCore.DomainModel;

namespace ISPU_Alarm.AppCore.Interfaces.Repository;

public interface IDbRepository : IAsyncDisposable
{
    IScheduleViewRepository ScheduleView { get; }
    IStatisticsRepository Statistics { get; }
    ILessonRepository Lessons { get; }
    IRepository<UserEvent> UserEvents { get; }
    IRepository<Subject> Subjects { get; }
    IRepository<Teacher> Teachers { get; }
    IRepository<Classroom> Classrooms { get; }
    IRepository<AcademicUnit> AcademicUnits { get; }
    IRepository<Timeslot, short> Timeslots { get; }
    IRepository<WeekDay, short> WeekDays { get; }
    IRepository<LessonType, short> LessonTypes { get; }
    IRepository<Questionnaire> Questionnaires { get; }

    // после сохранения перед следующим изменением нужно заново получить объект
    Task<int> SaveAsync();
}
