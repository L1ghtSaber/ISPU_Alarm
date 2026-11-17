using ApplicationCore.Interfaces.DTO;
using ApplicationCore.Interfaces.Services;

namespace ISPU_Alarm.ViewModels;

public class MainViewModel
{
    private readonly IScheduleService _service;

    public List<AcademicUnitDto> Units { get; private set; } = new();
    public List<TeacherDto> Teachers { get; private set; } = new();
    public List<TimeslotDto> Timeslots { get; private set; } = new();
    public List<WeekDayDto> WeekDays { get; private set; } = new();
    public List<LessonDto> Lessons { get; private set; } = new();

    public LessonDto? SelectedLesson { get; set; }
    public bool IsGroupSelected { get; set; } = true;
    public short SelectedWeek { get; set; } = 1;
    public int SelectedEntityIndex { get; set; } = -1;

    public MainViewModel(IScheduleService service)
    {
        _service = service;
    }

    public async Task InitializeAsync()
    {
        Timeslots = await _service.GetTimeslotsAsync();
        WeekDays = await _service.GetWeekDaysAsync();
        Units = await _service.GetAcademicUnitsAsync();
        Teachers = await _service.GetTeachersAsync();
    }

    public async Task ReloadScheduleAsync()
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

        Lessons = await _service.GetLessonsAsync(unitId, teacherId, SelectedWeek);
        SelectedLesson = null;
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