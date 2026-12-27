using ISPU_Alarm.Resources.Strings;
using ISPU_Alarm.AppCore.Interfaces.DTO;
using ISPU_Alarm.AppCore.Interfaces.Services;
using ISPU_Alarm.PL.ViewModels;

namespace ISPU_Alarm.PL.Views;

public partial class ReportsPage : ContentPage
{
    private readonly ReportsViewModel _vm;
    private bool _initialized;

    public ReportsPage(IReportsService reportsService, short initialWeek = 1)
    {
        InitializeComponent();
        _vm = new ReportsViewModel(reportsService);
        _initialized = false;

        RbWeek1.IsChecked = initialWeek == 1;
        RbWeek2.IsChecked = initialWeek != 1;

        Loaded += async (_, _) => await LoadAsync();
    }

    private short CurrentWeek => RbWeek1.IsChecked ? (short)1 : (short)2;

    private async Task LoadAsync()
    {
        try
        {
            await _vm.LoadAsync(CurrentWeek);
            if (_vm.Report is not null) Bind(_vm.Report);
            _initialized = true;
        }
        catch (Exception ex)
        {
            await DisplayAlert(Common.Error, ex.Message, Common.Ok);
        }
    }

    private async void OnWeekChanged(object sender, CheckedChangedEventArgs e)
    {
        if (!_initialized || !e.Value) return;
        await LoadAsync();
    }

    private void Bind(ReportDto r)
    {
        RoleLabel.Text = r.Role switch
        {
            "student" => Profile.StudentTitle,
            "teacher" => Profile.TeacherTitle,
            _ => "—"
        };
        TargetLabel.Text = r.TargetDisplay ?? "—";

        SleepLabel.Text = r.SleepHours.HasValue ? $"{r.SleepHours.Value:F1} ч" : "—";
        TravelLabel.Text = r.TravelMinutes.HasValue ? $"{r.TravelMinutes} мин" : "—";
        GetReadyLabel.Text = r.GetReadyMinutes.HasValue ? $"{r.GetReadyMinutes} мин" : "—";
        ExtraLabel.Text = r.ExtraBeforeLessonMinutes.HasValue ? $"{r.ExtraBeforeLessonMinutes} мин" : "—";

        TotalLessonsLabel.Text = r.TotalLessons.ToString();
        AvgLessonsLabel.Text = r.AverageLessonsPerDay.ToString("F2");
        BusiestDayLabel.Text = r.BusiestDayName is null
            ? "—"
            : $"{r.BusiestDayName} ({r.BusiestDayLessons} пар.)";
        FreeTimeLabel.Text = FormatMinutes(r.FreeMinutesPerDay);

        DaysView.ItemsSource = r.DaysLoad;
    }

    private static string FormatMinutes(int m)
        => $"{m / 60} ч {m % 60} мин";

    private async void OnClose(object sender, EventArgs e)
        => await Navigation.PopModalAsync();
}
