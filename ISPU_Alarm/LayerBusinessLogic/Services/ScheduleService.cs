using ISPU_Alarm.LayerBusinessLogic.Interfaces;
using ISPU_Alarm.LayerBusinessLogic.Models;

namespace ISPU_Alarm.LayerBusinessLogic.Services;

public class ScheduleService
{
    private readonly ILessonRepository _lessonRepo;
    private readonly ISubjectRepository _subjectRepo;
    private readonly ITeacherRepository _teacherRepo;
    private readonly IClassroomRepository _classroomRepo;
    private readonly ILessonTypeRepository _lessonTypeRepo;
    private readonly IWeekDayRepository _weekDayRepo;
    private readonly ITimeslotRepository _timeslotRepo;
    private readonly IAcademicUnitRepository _academicUnitRepo;
    private readonly IUserEventRepository _userEventRepo;

    public ScheduleService(
        ILessonRepository lessonRepo,
        ISubjectRepository subjectRepo,
        ITeacherRepository teacherRepo,
        IClassroomRepository classroomRepo,
        ILessonTypeRepository lessonTypeRepo,
        IWeekDayRepository weekDayRepo,
        ITimeslotRepository timeslotRepo,
        IAcademicUnitRepository academicUnitRepo,
        IUserEventRepository userEventRepo)
    {
        _lessonRepo = lessonRepo;
        _subjectRepo = subjectRepo;
        _teacherRepo = teacherRepo;
        _classroomRepo = classroomRepo;
        _lessonTypeRepo = lessonTypeRepo;
        _weekDayRepo = weekDayRepo;
        _timeslotRepo = timeslotRepo;
        _academicUnitRepo = academicUnitRepo;
        _userEventRepo = userEventRepo;
    }

    public async Task<List<AcademicUnit>> GetAcademicUnitsAsync()
        => await _academicUnitRepo.GetAcademicUnitsAsync();

    public async Task<List<Teacher>> GetTeachersAsync()
        => await _teacherRepo.GetTeachersAsync();

    public async Task<List<Timeslot>> GetTimeslotsAsync()
        => await _timeslotRepo.GetTimeslotsAsync();

    public async Task<List<WeekDay>> GetWeekDaysAsync()
        => await _weekDayRepo.GetWeekDaysAsync();

    public async Task<List<LessonType>> GetLessonTypesAsync()
        => await _lessonTypeRepo.GetLessonTypesAsync();

    public async Task<List<Subject>> GetSubjectsAsync()
        => await _subjectRepo.GetSubjectsAsync();

    public async Task<List<Classroom>> GetClassroomsAsync()
        => await _classroomRepo.GetClassroomsAsync();

    public async Task<List<Lesson>> GetLessonsAsync(
        int? academicUnitId = null,
        int? teacherId = null,
        short weekNumber = 1)
        => await _lessonRepo.GetLessonsAsync(academicUnitId, teacherId, weekNumber);

    public async Task<Lesson> AddLessonAsync(Lesson lesson)
    {
        string title = "Занятие";
        if (lesson.SubjectId.HasValue)
        {
            var subjects = await _subjectRepo.GetSubjectsAsync();
            var subject = subjects.FirstOrDefault(s => s.Id == lesson.SubjectId.Value);
            if (subject is not null) title = subject.Name;
        }

        var ue = new UserEvent { Title = title };
        ue = await _userEventRepo.AddAsync(ue);

        lesson.Id = ue.Id;
        await _lessonRepo.AddAsync(lesson);
        return lesson;
    }

    public async Task UpdateLessonAsync(Lesson lesson)
        => await _lessonRepo.UpdateAsync(lesson);

    public async Task DeleteLessonAsync(int lessonId)
    {
        var ue = await _userEventRepo.FindAsync(lessonId);
        if (ue is not null)
        {
            await _userEventRepo.DeleteAsync(lessonId);
            return;
        }

        await _lessonRepo.DeleteAsync(lessonId);
    }
}