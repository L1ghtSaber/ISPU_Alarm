using ISPU_Alarm.LayerBusinessLogic.Models;
using ISPU_Alarm.LayerBusinessLogic.Services;

namespace ISPU_Alarm.LayerPresentation.ViewModels;

public class LessonEditViewModel
{
    private readonly ScheduleService _service;
    private readonly Lesson? _original;
    private readonly int? _lockTeacherId;
    private readonly int? _lockUnitId;
    private readonly short? _lockWeekNumber;

    public Lesson Working { get; private set; } = new();

    public List<Subject> Subjects { get; private set; } = new();
    public List<Teacher> Teachers { get; private set; } = new();
    public List<Classroom> Classrooms { get; private set; } = new();
    public List<LessonType> Types { get; private set; } = new();
    public List<WeekDay> Days { get; private set; } = new();
    public List<Timeslot> Slots { get; private set; } = new();
    public List<AcademicUnit> Units { get; private set; } = new();

    public int SelectedSubjectIndex { get; set; } = -1;
    public int SelectedTeacherIndex { get; set; } = -1;
    public int SelectedClassroomIndex { get; set; } = -1;
    public int SelectedLessonTypeIndex { get; set; } = -1;
    public int SelectedWeekDayIndex { get; set; } = -1;
    public int SelectedTimeslotIndex { get; set; } = -1;
    public int SelectedWeekNumberIndex { get; set; } = 0;
    public int SelectedUnitIndex { get; set; } = -1;

    public bool IsTeacherLocked => _lockTeacherId.HasValue;
    public bool IsUnitLocked => _lockUnitId.HasValue;
    public bool IsWeekNumberLocked => _lockWeekNumber.HasValue;

    public LessonEditViewModel(
        ScheduleService service,
        Lesson? lesson,
        int? lockTeacherId = null,
        int? lockUnitId = null,
        short? lockWeekNumber = null)
    {
        _service = service;
        _original = lesson;
        _lockTeacherId = lockTeacherId;
        _lockUnitId = lockUnitId;
        _lockWeekNumber = lockWeekNumber;
    }

    public async Task InitializeAsync()
    {
        Subjects = await _service.GetSubjectsAsync();
        Teachers = await _service.GetTeachersAsync();
        Classrooms = await _service.GetClassroomsAsync();
        Types = await _service.GetLessonTypesAsync();
        Days = await _service.GetWeekDaysAsync();
        Slots = await _service.GetTimeslotsAsync();
        Units = await _service.GetAcademicUnitsAsync();

        if (_original is not null)
        {
            Working = _original;
            SelectedSubjectIndex = Subjects.FindIndex(s => s.Id == _original.SubjectId);
            SelectedTeacherIndex = Teachers.FindIndex(t => t.Id == _original.TeacherId);
            SelectedClassroomIndex = Classrooms.FindIndex(c => c.Id == _original.ClassroomId);
            SelectedLessonTypeIndex = Types.FindIndex(t => t.Id == _original.LessonTypeId);
            SelectedWeekDayIndex = Days.FindIndex(d => d.Id == _original.WeekDayId);
            SelectedTimeslotIndex = Slots.FindIndex(s => s.Id == _original.TimeslotId);
            SelectedWeekNumberIndex = (_original.WeekNumber ?? 1) - 1;
            SelectedUnitIndex = Units.FindIndex(u => u.Id == _original.AcademicUnitId);
        }
        else
        {
            Working = new Lesson();
            SelectedWeekNumberIndex = (_lockWeekNumber ?? 1) - 1;
            if (_lockTeacherId.HasValue)
                SelectedTeacherIndex = Teachers.FindIndex(t => t.Id == _lockTeacherId.Value);
            if (_lockUnitId.HasValue)
                SelectedUnitIndex = Units.FindIndex(u => u.Id == _lockUnitId.Value);
        }
    }

    public async Task SaveAsync()
    {
        Working.SubjectId = SelectedSubjectIndex >= 0 && SelectedSubjectIndex < Subjects.Count
            ? Subjects[SelectedSubjectIndex].Id : null;
        Working.ClassroomId = SelectedClassroomIndex >= 0 && SelectedClassroomIndex < Classrooms.Count
            ? Classrooms[SelectedClassroomIndex].Id : null;
        Working.LessonTypeId = SelectedLessonTypeIndex >= 0 && SelectedLessonTypeIndex < Types.Count
            ? Types[SelectedLessonTypeIndex].Id : null;
        Working.WeekDayId = SelectedWeekDayIndex >= 0 && SelectedWeekDayIndex < Days.Count
            ? Days[SelectedWeekDayIndex].Id : null;
        Working.TimeslotId = SelectedTimeslotIndex >= 0 && SelectedTimeslotIndex < Slots.Count
            ? Slots[SelectedTimeslotIndex].Id : null;

        Working.TeacherId = _lockTeacherId ??
            (SelectedTeacherIndex >= 0 && SelectedTeacherIndex < Teachers.Count
                ? Teachers[SelectedTeacherIndex].Id : null);

        Working.AcademicUnitId = _lockUnitId ??
            (SelectedUnitIndex >= 0 && SelectedUnitIndex < Units.Count
                ? Units[SelectedUnitIndex].Id : null);

        Working.WeekNumber = _lockWeekNumber ?? (short?)(SelectedWeekNumberIndex + 1);

        if (_original is null)
            await _service.AddLessonAsync(Working);
        else
            await _service.UpdateLessonAsync(Working);
    }
}