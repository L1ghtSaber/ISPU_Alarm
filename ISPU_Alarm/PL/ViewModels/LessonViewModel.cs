using ISPU_Alarm.AppCore.Interfaces.DTO;
using ISPU_Alarm.AppCore.Interfaces.Services;

namespace ISPU_Alarm.PL.ViewModels;

public class LessonEditViewModel
{
    private readonly IScheduleService _service;
    private readonly IScheduleReferenceService _references;
    private readonly LessonDto? _original;
    private readonly int? _lockTeacherId;
    private readonly int? _lockUnitId;
    private readonly short? _lockWeekNumber;

    private readonly SemaphoreSlim _dbLock = new(1, 1);
    public LessonDto Working { get; private set; } = new();

    public List<SubjectDto> Subjects { get; private set; } = new();
    public List<TeacherDto> Teachers { get; private set; } = new();
    public List<ClassroomDto> Classrooms { get; private set; } = new();
    public List<LessonTypeDto> Types { get; private set; } = new();
    public List<WeekDayDto> Days { get; private set; } = new();
    public List<TimeslotDto> Slots { get; private set; } = new();
    public List<AcademicUnitDto> Units { get; private set; } = new();

    public int SelectedSubjectIndex { get; set; } = -1;
    public HashSet<int> SelectedTeacherIds { get; } = new();
    public HashSet<int> SelectedClassroomIds { get; } = new();
    public int SelectedLessonTypeIndex { get; set; } = -1;
    public int SelectedWeekDayIndex { get; set; } = -1;
    public int SelectedTimeslotIndex { get; set; } = -1;
    public int SelectedWeekNumberIndex { get; set; } = 0;
    public int SelectedUnitIndex { get; set; } = -1;

    public int? LockedTeacherId => _lockTeacherId;
    private bool HasMultipleUnits => _original is { AcademicUnitIds.Count: > 1 };
    public bool IsUnitLocked => _lockUnitId.HasValue || HasMultipleUnits;
    public bool IsWeekNumberLocked => _lockWeekNumber.HasValue;

    public LessonEditViewModel(
        IScheduleService service, IScheduleReferenceService references,
        LessonDto? lesson,
        int? lockTeacherId = null,
        int? lockUnitId = null,
        short? lockWeekNumber = null)
    {
        _service = service;
        _references = references;
        _original = lesson;
        _lockTeacherId = lockTeacherId;
        _lockUnitId = lockUnitId;
        _lockWeekNumber = lockWeekNumber;
    }

    public async Task InitializeAsync()
    {
        await _dbLock.WaitAsync();
        try
        {
            Subjects = await _references.GetSubjectsAsync();
            Teachers = await _references.GetTeachersAsync();
            Classrooms = await _references.GetClassroomsAsync();
            Types = await _references.GetLessonTypesAsync();
            Days = await _references.GetWeekDaysAsync();
            Slots = await _references.GetTimeslotsAsync();
            Units = await _references.GetAcademicUnitsAsync();

            SelectedTeacherIds.Clear();
            SelectedClassroomIds.Clear();

            if (_original is not null)
            {
                Working = new LessonDto { Id = _original.Id, Note = _original.Note };
                SelectedSubjectIndex = Subjects.FindIndex(s => s.Id == _original.SubjectId);
                SelectedTeacherIds.UnionWith(_original.TeacherIds);
                SelectedClassroomIds.UnionWith(_original.ClassroomIds);
                SelectedLessonTypeIndex = Types.FindIndex(t => t.Id == _original.LessonTypeId);
                SelectedWeekDayIndex = Days.FindIndex(d => d.Id == _original.WeekDayId);
                SelectedTimeslotIndex = Slots.FindIndex(s => s.Id == _original.TimeslotId);
                SelectedWeekNumberIndex = (_original.WeekNumber ?? 1) - 1;
                if (HasMultipleUnits)
                {
                    // старый список показывает весь состав одной строкой
                    Units.Add(new AcademicUnitDto { FullName = _original.AcademicUnitDisplay });
                    SelectedUnitIndex = Units.Count - 1;
                }
                else
                    SelectedUnitIndex = Units.FindIndex(u => _original.AcademicUnitIds.Contains(u.Id));
            }
            else
            {
                Working = new LessonDto();
                SelectedWeekNumberIndex = (_lockWeekNumber ?? 1) - 1;
                if (_lockTeacherId.HasValue)
                    SelectedTeacherIds.Add(_lockTeacherId.Value);
                if (_lockUnitId.HasValue)
                    SelectedUnitIndex = Units.FindIndex(u => u.Id == _lockUnitId.Value);
            }
        }
        finally
        {
            _dbLock.Release();
        }
    }

    public async Task SaveAsync()
    {
        await _dbLock.WaitAsync();
        try
        {
            Working.SubjectId = SelectedSubjectIndex >= 0 && SelectedSubjectIndex < Subjects.Count
                ? Subjects[SelectedSubjectIndex].Id : null;
            Working.ClassroomIds = SelectedClassroomIds.OrderBy(id => id).ToList();
            Working.LessonTypeId = SelectedLessonTypeIndex >= 0 && SelectedLessonTypeIndex < Types.Count
                ? Types[SelectedLessonTypeIndex].Id : null;
            Working.WeekDayId = SelectedWeekDayIndex >= 0 && SelectedWeekDayIndex < Days.Count
                ? Days[SelectedWeekDayIndex].Id : null;
            Working.TimeslotId = SelectedTimeslotIndex >= 0 && SelectedTimeslotIndex < Slots.Count
                ? Slots[SelectedTimeslotIndex].Id : null;

            if (_lockTeacherId.HasValue) SelectedTeacherIds.Add(_lockTeacherId.Value);
            Working.TeacherIds = SelectedTeacherIds.OrderBy(id => id).ToList();

            int? selected = SelectedUnitIndex >= 0 && SelectedUnitIndex < Units.Count
                ? Units[SelectedUnitIndex].Id : null;
            if (HasMultipleUnits || (_original != null && IsUnitLocked && _original.AcademicUnitIds.Count > 0))
                Working.AcademicUnitIds = _original!.AcademicUnitIds.ToList();
            else
                Working.AcademicUnitIds = (_lockUnitId ?? selected) is int unitId ? [unitId] : [];

            Working.WeekNumber = _lockWeekNumber ?? (short?)(SelectedWeekNumberIndex + 1);

            if (Working.AcademicUnitIds.Count == 0 || !Working.WeekDayId.HasValue || !Working.TimeslotId.HasValue
                || Working.WeekNumber is not (1 or 2))
                throw new InvalidOperationException("Укажите группу, день недели, время и номер недели.");

            if (_original is null)
                await _service.AddLessonAsync(Working);
            else
                await _service.UpdateLessonAsync(Working);
        }
        finally
        {
            _dbLock.Release();
        }
    }
}
