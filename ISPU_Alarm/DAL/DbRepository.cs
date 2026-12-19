using ISPU_Alarm.AppCore.DomainModel;
using ISPU_Alarm.AppCore.Interfaces.Repository;
using ISPU_Alarm.DAL.Repositories;

namespace ISPU_Alarm.DAL;

public class DbRepository : IDbRepository
{
    private readonly IspuAlarmContext _context;

    private IScheduleViewRepository? _scheduleView;
    private IStatisticsRepository? _statistics;
    public IScheduleViewRepository ScheduleView => _scheduleView ??= new ScheduleViewRepository(_context);
    public IStatisticsRepository Statistics => _statistics ??= new StatisticsRepository(_context);

    private ILessonRepository? _lessons;
    private IRepository<UserEvent>? _userEvents;
    private IRepository<Subject>? _subjects;
    private IRepository<Teacher>? _teachers;
    private IRepository<Classroom>? _classrooms;
    private IRepository<AcademicUnit>? _academicUnits;
    private IRepository<Timeslot, short>? _timeslots;
    private IRepository<WeekDay, short>? _weekDays;
    private IRepository<LessonType, short>? _lessonTypes;
    private IRepository<Questionnaire>? _questionnaires;

    public DbRepository(IspuAlarmContext context)
    {
        _context = context;
    }
    
    // public DbRepository(string connectionString)
    // {
    //     _context = new IspuAlarmContext(connectionString);
    // }

    public ILessonRepository Lessons => _lessons ??= new LessonRepository(_context);
    public IRepository<UserEvent> UserEvents => _userEvents ??= new UserEventRepository(_context);
    public IRepository<Subject> Subjects => _subjects ??= new SubjectRepository(_context);
    public IRepository<Teacher> Teachers => _teachers ??= new TeacherRepository(_context);
    public IRepository<Classroom> Classrooms => _classrooms ??= new ClassroomRepository(_context);
    public IRepository<AcademicUnit> AcademicUnits => _academicUnits ??= new AcademicUnitRepository(_context);
    public IRepository<Timeslot, short> Timeslots => _timeslots ??= new TimeslotRepository(_context);
    public IRepository<WeekDay, short> WeekDays => _weekDays ??= new WeekDayRepository(_context);
    public IRepository<LessonType, short> LessonTypes => _lessonTypes ??= new LessonTypeRepository(_context);
    public IRepository<Questionnaire> Questionnaires => _questionnaires ??= new QuestionnaireRepository(_context);

    public async Task<int> SaveAsync()
    {
        try
        {
            return await _context.SaveChangesAsync();
        }
        finally
        {
            _context.ChangeTracker.Clear();
        }
    }

    public ValueTask DisposeAsync()
        => _context.DisposeAsync();
}
