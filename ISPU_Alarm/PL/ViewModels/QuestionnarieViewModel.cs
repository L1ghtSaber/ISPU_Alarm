using ISPU_Alarm.AppCore.Interfaces.DTO;
using ISPU_Alarm.AppCore.Interfaces.Services;

namespace ISPU_Alarm.PL.ViewModels;

public class QuestionnaireViewModel
{
    private readonly IQuestionnaireService _questionnaireService;
    private readonly IScheduleService _scheduleService;

    private readonly SemaphoreSlim _dbLock = new(1, 1);
    public QuestionnaireDto Working { get; private set; } = new();
    public List<AcademicUnitDto> Units { get; private set; } = new();
    public List<TeacherDto> Teachers { get; private set; } = new();

    public int SelectedRoleIndex { get; set; } = 0;
    public int SelectedTargetIndex { get; set; } = 0;

    public string TravelMinutesText { get; set; } = "";
    public string GetReadyMinutesText { get; set; } = "";
    public string ExtraBeforeLessonMinutesText { get; set; } = "";
    public string HomeworkIntervalMinutesText { get; set; } = "";
    public string SleepMinutesText { get; set; } = "";

    public TimeSpan? WakeUpTime { get; set; }
    public TimeSpan? LeaveHomeTime { get; set; }
    public TimeSpan? ArriveUniversityTime { get; set; }
    public TimeSpan? StartHomeworkTime { get; set; }

    public bool IsStudent => SelectedRoleIndex == 0;

    public QuestionnaireViewModel(IQuestionnaireService questionnaireService, IScheduleService scheduleService)
    {
        _questionnaireService = questionnaireService;
        _scheduleService = scheduleService;
    }

    public async Task InitializeAsync()
    {
        await _dbLock.WaitAsync();
        try
        {
            Units = await _scheduleService.GetAcademicUnitsAsync();
            Teachers = await _scheduleService.GetTeachersAsync();
            Working = await _questionnaireService.GetAsync();

            SelectedRoleIndex = Working.IsTeacher ? 1 : 0;
            ResolveTargetSelectionFromWorking();

            TravelMinutesText = Working.TravelMinutes?.ToString() ?? "";
            GetReadyMinutesText = Working.GetReadyMinutes?.ToString() ?? "";
            ExtraBeforeLessonMinutesText = Working.ExtraBeforeLessonMinutes?.ToString() ?? "";
            HomeworkIntervalMinutesText = Working.HomeworkIntervalMinutes?.ToString() ?? "";
            SleepMinutesText = Working.SleepMinutes?.ToString() ?? "";

            WakeUpTime = Working.WakeUpTime;
            LeaveHomeTime = Working.LeaveHomeTime;
            ArriveUniversityTime = Working.ArriveUniversityTime;
            StartHomeworkTime = Working.StartHomeworkTime;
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
            Working.Role = IsStudent ? "student" : "teacher";

            if (IsStudent)
            {
                Working.AcademicUnitId = SelectedTargetIndex > 0 && SelectedTargetIndex - 1 < Units.Count
                    ? Units[SelectedTargetIndex - 1].Id
                    : null;
                Working.TeacherId = null;
            }
            else
            {
                Working.TeacherId = SelectedTargetIndex > 0 && SelectedTargetIndex - 1 < Teachers.Count
                    ? Teachers[SelectedTargetIndex - 1].Id
                    : null;
                Working.AcademicUnitId = null;
            }

            Working.TravelMinutes = ParseShort(TravelMinutesText);
            Working.GetReadyMinutes = ParseShort(GetReadyMinutesText);
            Working.ExtraBeforeLessonMinutes = ParseShort(ExtraBeforeLessonMinutesText);
            Working.HomeworkIntervalMinutes = ParseShort(HomeworkIntervalMinutesText);
            Working.SleepMinutes = ParseShort(SleepMinutesText);

            Working.WakeUpTime = WakeUpTime;
            Working.LeaveHomeTime = LeaveHomeTime;
            Working.ArriveUniversityTime = ArriveUniversityTime;
            Working.StartHomeworkTime = StartHomeworkTime;
            
            await _questionnaireService.SaveAsync(Working);
        }
        finally
        {
            _dbLock.Release();
        }
    }

    public void ResolveTargetSelectionFromWorking()
    {
        if (IsStudent)
        {
            if (Working.AcademicUnitId.HasValue)
            {
                int idx = Units.FindIndex(u => u.Id == Working.AcademicUnitId.Value);
                SelectedTargetIndex = idx >= 0 ? idx + 1 : 0;
            }
            else
            {
                SelectedTargetIndex = 0;
            }
        }
        else
        {
            if (Working.TeacherId.HasValue)
            {
                int idx = Teachers.FindIndex(t => t.Id == Working.TeacherId.Value);
                SelectedTargetIndex = idx >= 0 ? idx + 1 : 0;
            }
            else
            {
                SelectedTargetIndex = 0;
            }
        }
    }

    public List<string> GetTargetItems()
    {
        var list = new List<string> { "-отсутствует в списке-" };
        if (IsStudent)
            list.AddRange(Units.Select(u => u.Display));
        else
            list.AddRange(Teachers.Select(t => t.Name ?? ""));
        return list;
    }

    public string? GetTargetHint()
    {
        if (SelectedTargetIndex > 0) return null;

        if (IsStudent && Working.LastAcademicUnitId.HasValue)
        {
            var u = Units.FirstOrDefault(x => x.Id == Working.LastAcademicUnitId.Value);
            return u is null ? null : $"Будет использоваться загруженность по: {u.Display}";
        }

        if (!IsStudent && Working.LastTeacherId.HasValue)
        {
            var t = Teachers.FirstOrDefault(x => x.Id == Working.LastTeacherId.Value);
            return t is null ? null : $"Будет использоваться загруженность по: {t.Name}";
        }

        return null;
    }

    private static short? ParseShort(string? text)
        => short.TryParse(text, out var v) ? v : null;
}
