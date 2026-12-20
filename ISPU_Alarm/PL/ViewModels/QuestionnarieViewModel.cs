using ISPU_Alarm.AppCore.Helpers;
using ISPU_Alarm.AppCore.Interfaces.DTO;
using ISPU_Alarm.AppCore.Interfaces.Services;

namespace ISPU_Alarm.PL.ViewModels;

public class QuestionnaireViewModel
{
    private readonly IQuestionnaireService _questionnaireService;
    private readonly IScheduleReferenceService _references;

    public QuestionnaireDto Working { get; private set; } = new();
    public List<AcademicUnitDto> Units { get; private set; } = new();
    public List<TeacherDto> Teachers { get; private set; } = new();
    public bool IsStudent => Working.Role != "teacher";
    public bool IsSaved => Working.IsSaved;
    public string TargetText { get => Working.TargetText ?? ""; set => Working.TargetText = value; }
    public short[] Durations { get; private set; } = new short[5];
    public TimeSpan[] Times { get; private set; } = new TimeSpan[5];

    public QuestionnaireViewModel(IQuestionnaireService questionnaireService, IScheduleReferenceService references)
    {
        _questionnaireService = questionnaireService;
        _references = references;
    }

    public async Task RefreshReferencesAsync()
    {
        var units = await _references.GetAcademicUnitsAsync();
        var teachers = await _references.GetTeachersAsync();
        Units = units;
        Teachers = teachers;
    }

    public async Task InitializeAsync()
    {
        await RefreshReferencesAsync();
        Working = await _questionnaireService.GetAsync();
        Working.Role ??= "student";
        Durations = [Working.GetReadyMinutes ?? 60, Working.TravelMinutes ?? 120,
            Working.ExtraBeforeLessonMinutes ?? 30, Working.HomeworkIntervalMinutes ?? 120, Working.SleepMinutes ?? 480];
        Times = [Working.WakeUpTime ?? TimeSpan.FromHours(5), TimeSpan.Zero, TimeSpan.Zero,
            Working.StartHomeworkTime ?? TimeSpan.FromHours(16), TimeSpan.Zero];
        QuestionnaireTime.RecalculateMorning(Durations, Times);
        if (!Working.IsSaved) TargetText = "";
    }

    public void SelectRole(bool student)
    {
        if (student == IsStudent) return;
        Working.Role = student ? "student" : "teacher";
        TargetText = "";
    }

    public List<string> GetTargetItems(string? query = null)
    {
        IEnumerable<string> items = IsStudent ? Units.Where(u => u.SubNumber != null).Select(u => u.Display)
            : Teachers.Select(t => t.Name ?? "");
        query = query?.Trim();
        if (!string.IsNullOrEmpty(query) && query != QuestionnaireTargetNormalizer.EmptyTarget)
            items = items.Where(s => s.Contains(query, StringComparison.CurrentCultureIgnoreCase));
        var result = items.Where(s => !string.IsNullOrWhiteSpace(s) && s != QuestionnaireTargetNormalizer.EmptyTarget)
            .Distinct(StringComparer.CurrentCultureIgnoreCase).OrderBy(s => s, StringComparer.CurrentCultureIgnoreCase).ToList();
        result.Insert(0, QuestionnaireTargetNormalizer.EmptyTarget);
        return result;
    }

    public void SetDuration(int index, short value)
        => QuestionnaireTime.SetDuration(Durations, Times, index, value);

    public void SetTime(int index, TimeSpan value)
        => QuestionnaireTime.SetTime(Durations, Times, index, value);

    public async Task SaveAsync()
    {
        Working.GetReadyMinutes = Durations[0];
        Working.TravelMinutes = Durations[1];
        Working.ExtraBeforeLessonMinutes = Durations[2];
        Working.HomeworkIntervalMinutes = Durations[3];
        Working.SleepMinutes = Durations[4];
        Working.WakeUpTime = Times[0];
        Working.LeaveHomeTime = Times[1];
        // для проверки анкеты передаём прибытие без времени подготовки
        Working.ArriveUniversityTime = QuestionnaireTime.Shift(Times[1], Durations[1]);
        Working.StartHomeworkTime = Times[3];
        Working.BedTime = Times[4];
        await _questionnaireService.SaveAsync(Working);
        // добавляем сохранённое вручную значение в локальный справочник
        if (IsStudent && Working.AcademicUnitId is int unitId && Units.All(u => u.Id != unitId))
            Units.Add(new AcademicUnitDto
            {
                Id = unitId, FullName = Working.TargetText,
                SubNumber = QuestionnaireTargetNormalizer.ParseSubgroup(Working.TargetText!).SubNumber
            });
        if (!IsStudent && Working.TeacherId is int teacherId && Teachers.All(t => t.Id != teacherId))
            Teachers.Add(new TeacherDto { Id = teacherId, Name = Working.TargetText });
    }
}
