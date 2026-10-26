using ISPU_Alarm.LayerBusinessLogic.Models;
using ISPU_Alarm.LayerBusinessLogic.Services;

namespace ISPU_Alarm.LayerPresentation.ViewModels;

public class MainViewModel
{
    private readonly ScheduleService _service;

    public List<AcademicUnit> Units { get; private set; } = new();
    public List<Teacher> Teachers { get; private set; } = new();
    public List<Timeslot> Timeslots { get; private set; } = new();
    public List<WeekDay> WeekDays { get; private set; } = new();
    public List<Lesson> Lessons { get; private set; } = new();

    public Lesson? SelectedLesson { get; set; }
    public bool IsGroupSelected { get; set; } = true;
    public short SelectedWeek { get; set; } = 1;
    public int SelectedEntityIndex { get; set; } = -1;

    public MainViewModel(ScheduleService service)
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

    public ScheduleService GetService() => _service;
}