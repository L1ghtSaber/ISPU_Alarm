using ISPU_Alarm.AppCore.Interfaces.Services;
using ISPU_Alarm.PL.ViewModels;

namespace ISPU_Alarm.PL.Views;

public partial class QuestionnairePage : ContentPage
{
    private readonly QuestionnaireViewModel _vm;
    private bool _suppressRoleChange;

    public QuestionnairePage(IQuestionnaireService questionnaireService, IScheduleService scheduleService)
    {
        InitializeComponent();
        _vm = new QuestionnaireViewModel(questionnaireService, scheduleService);
        Loaded += async (_, _) => await InitAsync();
    }

    private async Task InitAsync()
    {
        try
        {
            await _vm.InitializeAsync();

            RolePicker.ItemsSource = new List<string> { "Студент", "Преподаватель" };

            _suppressRoleChange = true;
            RolePicker.SelectedIndex = _vm.SelectedRoleIndex;
            _suppressRoleChange = false;

            RefreshTargetPicker();

            TravelEntry.Text = _vm.TravelMinutesText;
            GetReadyEntry.Text = _vm.GetReadyMinutesText;
            ExtraEntry.Text = _vm.ExtraBeforeLessonMinutesText;
            HomeworkEntry.Text = _vm.HomeworkIntervalMinutesText;
            SleepEntry.Text = _vm.SleepMinutesText;

            WakeUpPicker.Time = _vm.WakeUpTime ?? TimeSpan.FromHours(7);
            LeaveHomePicker.Time = _vm.LeaveHomeTime ?? TimeSpan.FromHours(8);
            ArriveUniPicker.Time = _vm.ArriveUniversityTime ?? TimeSpan.FromHours(9);
            StartHomeworkPicker.Time = _vm.StartHomeworkTime ?? TimeSpan.FromHours(19);
        }
        catch (Exception ex)
        {
            await DisplayAlert("Error", ex.Message, "OK");
        }
    }

    private void RefreshTargetPicker()
    {
        TargetLabel.Text = _vm.IsStudent ? "Группа:" : "Преподаватель:";
        TargetPicker.ItemsSource = _vm.GetTargetItems();
        TargetPicker.SelectedIndex = _vm.SelectedTargetIndex;
        UpdateTargetHint();
    }

    private void UpdateTargetHint()
    {
        var hint = _vm.GetTargetHint();
        TargetHintLabel.Text = hint ?? "";
        TargetHintLabel.IsVisible = !string.IsNullOrEmpty(hint);
    }

    private void OnRoleChanged(object sender, EventArgs e)
    {
        if (_suppressRoleChange) return;

        _vm.SelectedRoleIndex = RolePicker.SelectedIndex;
        _vm.ResolveTargetSelectionFromWorking();
        RefreshTargetPicker();
    }

    private void OnTargetChanged(object sender, EventArgs e)
    {
        _vm.SelectedTargetIndex = TargetPicker.SelectedIndex;
        UpdateTargetHint();
    }

    private async void OnSave(object sender, EventArgs e)
    {
        try
        {
            _vm.SelectedRoleIndex = RolePicker.SelectedIndex;
            _vm.SelectedTargetIndex = TargetPicker.SelectedIndex;
            _vm.TravelMinutesText = TravelEntry.Text ?? "";
            _vm.GetReadyMinutesText = GetReadyEntry.Text ?? "";
            _vm.ExtraBeforeLessonMinutesText = ExtraEntry.Text ?? "";
            _vm.HomeworkIntervalMinutesText = HomeworkEntry.Text ?? "";
            _vm.SleepMinutesText = SleepEntry.Text ?? "";
            _vm.WakeUpTime = WakeUpPicker.Time;
            _vm.LeaveHomeTime = LeaveHomePicker.Time;
            _vm.ArriveUniversityTime = ArriveUniPicker.Time;
            _vm.StartHomeworkTime = StartHomeworkPicker.Time;

            await _vm.SaveAsync();
            await Navigation.PopModalAsync();
        }
        catch (Exception ex)
        {
            await DisplayAlert("Error", ex.Message, "OK");
        }
    }

    private async void OnCancel(object sender, EventArgs e)
        => await Navigation.PopModalAsync();
}
