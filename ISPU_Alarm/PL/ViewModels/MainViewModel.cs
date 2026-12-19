using ISPU_Alarm.AppCore.Interfaces.DTO;
using ISPU_Alarm.AppCore.Interfaces.Services;

namespace ISPU_Alarm.PL.ViewModels;

public class MainViewModel
{
    private readonly IScheduleService _service;
    private readonly IScheduleReferenceService _references;
    private readonly IQuestionnaireService _questionnaireService;

    private readonly SemaphoreSlim _dbLock = new(1, 1);

    public List<AcademicUnitDto> Units { get; private set; } = new();
    public List<TeacherDto> Teachers { get; private set; } = new();
    public List<TimeslotDto> Timeslots { get; private set; } = new();
    public List<WeekDayDto> WeekDays { get; private set; } = new();
    public List<LessonDto> Lessons { get; private set; } = new();

    public LessonDto? SelectedLesson { get; set; }
    public bool IsGroupSelected { get; set; } = true;
    public short SelectedWeek { get; set; } = 1;
    public int SelectedEntityIndex { get; set; } = -1;

    public MainViewModel(IScheduleService service, IScheduleReferenceService references, IQuestionnaireService questionnaireService)
    {
        _service = service;
        _references = references;
        _questionnaireService = questionnaireService;
    }

    public async Task InitializeAsync()
    {
        await _dbLock.WaitAsync();
        try
        {
            Timeslots = await _references.GetTimeslotsAsync();
            WeekDays = await _references.GetWeekDaysAsync();
            Units = (await _references.GetAcademicUnitsAsync()).Where(u => u.SubNumber != null).ToList();
            Teachers = await _references.GetTeachersAsync();

            var q = await _questionnaireService.GetAsync();
            var view = await _service.GetScheduleViewAsync();

            if (q.IsTeacher)
            {
                IsGroupSelected = false;
                int? id = q.TeacherId ?? view.LastTeacherId;
                SelectedEntityIndex = id.HasValue
                    ? Teachers.FindIndex(t => t.Id == id.Value)
                    : -1;

                if (SelectedEntityIndex < 0 && Teachers.Count > 0)
                    SelectedEntityIndex = 0;
            }
            else
            {
                IsGroupSelected = true;
                int? id = q.AcademicUnitId ?? view.LastAcademicUnitId;
                SelectedEntityIndex = id.HasValue
                    ? Units.FindIndex(u => u.Id == id.Value)
                    : -1;

                if (SelectedEntityIndex < 0 && Units.Count > 0)
                    SelectedEntityIndex = 0;
            }
        }
        finally
        {
            _dbLock.Release();
        }
    }

    public async Task ReloadScheduleAsync()
    {
        await _dbLock.WaitAsync();
        try
        {
            int? unitId = null;
            int? teacherId = null;

            if (SelectedEntityIndex >= 0)
            {
                if (IsGroupSelected && SelectedEntityIndex < Units.Count)
                    unitId = Units[SelectedEntityIndex].Id;
                else if (!IsGroupSelected && SelectedEntityIndex < Teachers.Count)
                    teacherId = Teachers[SelectedEntityIndex].Id;
            }

            Lessons = unitId.HasValue || teacherId.HasValue
                ? await _service.GetLessonsAsync(unitId, teacherId, SelectedWeek)
                : new List<LessonDto>();
            SelectedLesson = null;

            if (unitId.HasValue || teacherId.HasValue)
                await _service.UpdateLastScheduleViewAsync(unitId, teacherId);
        }
        finally
        {
            _dbLock.Release();
        }
    }

    public int? CurrentLockedTeacherId()
    {
        if (IsGroupSelected) return null;
        return SelectedEntityIndex >= 0 && SelectedEntityIndex < Teachers.Count
            ? Teachers[SelectedEntityIndex].Id
            : null;
    }

    public int? CurrentLockedUnitId()
    {
        if (!IsGroupSelected) return null;
        return SelectedEntityIndex >= 0 && SelectedEntityIndex < Units.Count
            ? Units[SelectedEntityIndex].Id
            : null;
    }

    public IScheduleService GetService() => _service;
}
