using System.Globalization;
using ISPU_Alarm.AppCore.Enums;
using ISPU_Alarm.AppCore.Interfaces.DTO;
using ISPU_Alarm.AppCore.Interfaces.Services;
using ISPU_Alarm.PL.ViewModels;
using ISPU_Alarm.Resources.Strings;
using static ISPU_Alarm.AppCore.Helpers.EditorFormats;
using static ISPU_Alarm.PL.Controls.EditorFields;
using static ISPU_Alarm.PL.Helpers.DrawableElement;

namespace ISPU_Alarm.PL.Views;

public partial class ReportsPage : ContentView
{
    private static readonly CultureInfo Russian = CultureInfo.GetCultureInfo("ru-RU");
    private readonly ReportsViewModel _vm;
    private readonly Entry _from = Input(Common.DateHint, 17);
    private readonly Entry _through = Input(Common.DateHint, 17);
    private readonly List<Button> _buttons = [];
    private readonly List<Action> _collapse = [];
    private static readonly (ReportPeriod Period, string Title)[] Choices =
    [
        (ReportPeriod.TODAY, Reports.Today), (ReportPeriod.WEEK, Reports.Week),
        (ReportPeriod.TWO_WEEKS, Reports.TwoWeeks), (ReportPeriod.MONTH, Reports.Month),
        (ReportPeriod.SEMESTER, Reports.Semester), (ReportPeriod.CUSTOM, Reports.Custom)
    ];

    public ReportsPage(IReportsService reportsService)
    {
        InitializeComponent();
        BindingContext = _vm = new ReportsViewModel(reportsService);
        foreach (var row in Choices.Chunk(3))
            Periods.Children.Add(Segments(row.Select(item => item.Period.ToString()).ToArray(),
                _ => false, key =>
                {
                    EndEditing();
                    _vm.SelectCommand.Execute(Enum.Parse<ReportPeriod>(key));
                }, buttons: _buttons, labels: row.Select(item => item.Title).ToArray()));

        Dates.Children.Add(BoundsRow(Reports.From, DateInput(_from, Reports.From, () => IsVisible && _vm.Custom),
            Reports.Through, DateInput(_through, Reports.Through, () => IsVisible && _vm.Custom)));
        SemanticProperties.SetDescription(_from, Reports.From);
        SemanticProperties.SetDescription(_through, Reports.Through);
        _from.TextChanged += OnDateChanged;
        _through.TextChanged += OnDateChanged;
        _from.Completed += (_, _) => _through.Focus();
        _through.Completed += (_, _) => Build();
        BuildAction.Content = ActionButton(Reports.Build, "action_confirm_small.png", Reports.Build, Build);

        _vm.PropertyChanged += (_, e) =>
        {
            if (e.PropertyName == nameof(_vm.Period)) UpdatePeriodButtons();
            if (e.PropertyName == nameof(_vm.Report)) ShowReport(_vm.Report);
        };
        SizeChanged += (_, _) =>
        {
            if (Width > 0) Body.WidthRequest = Math.Min(Width, 960);
        };
    }

    private void UpdatePeriodButtons()
    {
        for (int i = 0; i < _buttons.Count; i++)
        {
            var button = _buttons[i];
            bool selected = Choices[i].Period == _vm.Period;
            // оба цвета задаются через ресурсы, чтобы прежнее выделение сбрасывалось
            SetOption(button, Choices[i].Title, selected, list: true);
            if (selected) button.SetDynamicResource(VisualElement.BackgroundColorProperty, "Gray200");
        }
    }

    private void OnDateChanged(object? sender, TextChangedEventArgs e)
        => _vm.SetDates(_from.Text ?? "", _through.Text ?? "");

    private void EndEditing()
    {
        _from.Unfocus();
        _through.Unfocus();
    }

    private void Build()
    {
        EndEditing();
        if (_vm.BuildCommand.CanExecute(null)) _vm.BuildCommand.Execute(null);
    }

    internal void ApplyProfile(bool student, string target)
    {
        _vm.Reset();
        _from.Text = _through.Text = "";
        ShowOwner(student, target);
    }

    private void ShowOwner(bool student, string? target)
    {
        RoleValue.Text = student ? Reports.Student : Reports.Teacher;
        TargetLabel.Text = student ? Reports.Subgroup : Reports.TeacherName;
        TargetValue.Text = string.IsNullOrWhiteSpace(target) ? Reports.NoData : target;
    }

    internal Task ShowAsync() => Task.WhenAll(_vm.ShowAsync(), Scroll.ScrollToAsync(0, 0, false));

    internal void Leave()
    {
        EndEditing();
        _vm.Leave();
    }

    internal bool Cancel()
    {
        if (!_vm.Busy) return false;
        _vm.Cancel();
        return true;
    }

    private static void Metric(VerticalStackLayout panel, string title, string? value)
    {
        var label = Text(string.IsNullOrWhiteSpace(value) ? Reports.NoData : value, 16);
        label.HorizontalTextAlignment = TextAlignment.End;
        panel.Children.Add(Row(title, label));
    }

    private void AddSection(string title, Action<VerticalStackLayout> fill, bool open = false)
    {
        var header = new ContentView();
        var body = new VerticalStackLayout { Spacing = 6 };
        void SetOpen(bool expanded)
        {
            if (header.Content != null && open == expanded) return;
            open = expanded;
            header.Content = Section(title, null, open, () => SetOpen(!open), size: PeriodLabel.FontSize);
            if (open && body.Children.Count == 0) fill(body);
            body.IsVisible = open;
        }
        SetOpen(open);
        _collapse.Add(() => SetOpen(false));
        Sections.Children.Add(header);
        Sections.Children.Add(body);
    }

    private void CollapseAll()
    {
        foreach (var collapse in _collapse) collapse();
    }

    private static string? Duration(double? minutes, bool signed = false)
    {
        if (minutes == null) return null;
        int value = (int)Math.Round(minutes.Value, MidpointRounding.AwayFromZero);
        string sign = value < 0 ? "-" : signed && value > 0 ? "+" : "";
        return sign + TimeText(Math.Abs(value));
    }

    private static string? Number(double? value) => value?.ToString("0.##", Russian);

    private static string? DismissTime(double? seconds)
    {
        if (seconds == null) return null;
        long value = (long)Math.Round(seconds.Value, MidpointRounding.AwayFromZero);
        return string.Format(Russian, Reports.DismissTimeFormat, value / 3600, value / 60 % 60, value % 60);
    }

    private static string Day(DateOnly date, string? value) =>
        string.Format(Russian, Reports.DayValueFormat, value, string.Format(Russian, Reports.DayFormat, date));

    private static string? Day(ReportDayDto? day) => day == null ? null : Day(day.Date, Duration(day.Minutes));

    private void ShowReport(ReportDto? report)
    {
        Sections.IsVisible = false;
        _collapse.Clear();
        Sections.Children.Clear();
        if (report == null) return;

        bool student = report.Role == "student";
        ShowOwner(student, report.TargetDisplay);
        var dates = Text(report.From == report.Through ? string.Format(Russian, Reports.DayFormat, report.From)
            : string.Format(Russian, Reports.PeriodFormat, report.From, report.Through), 16);
        dates.HorizontalTextAlignment = TextAlignment.Center;
        Sections.Children.Add(ActionButton(Reports.CollapseAll, "action_rollup.png", Reports.CollapseAll, CollapseAll));
        Sections.Children.Add(Line(4));
        Sections.Children.Add(dates);
        Sections.Children.Add(Line(4));

        var sleep = report.Sleep;
        var homework = report.Homework;
        AddSection(Reports.Main, panel =>
        {
            Metric(panel, Reports.AverageFreeTime, Duration(report.FreeMinutesPerDay));
            Metric(panel, Reports.AverageLessonTime, Duration(report.AverageLessonMinutes));
            Metric(panel, Reports.AveragePersonalTime, Duration(report.AveragePersonalMinutes));
            Metric(panel, Reports.LessonAndFreeDays, string.Format(Reports.DayCountsFormat, report.LessonDays, report.FreeDays));
            Metric(panel, Reports.AverageSleep, Duration(sleep.AverageMinutes));
            Metric(panel, Reports.SleepDifference, sleep.DifferencePercent?.ToString("+0.##;-0.##;0", Russian));
            Metric(panel, Reports.AverageHomework, Duration(homework.AverageMinutes));
            Metric(panel, Reports.HomeworkDifference, Duration(homework.DifferenceMinutes, true));
        }, open: true);

        AddSection(Reports.Schedule, panel =>
        {
            Metric(panel, Reports.AverageFirstLesson, Duration(report.AverageFirstLesson?.TotalMinutes));
            Metric(panel, Reports.AverageLastLessonEnd, Duration(report.AverageLastLessonEnd?.TotalMinutes));
            Metric(panel, Reports.MostLessons, report.BusiestLessonDate is DateOnly date
                ? Day(date, report.BusiestDayLessons.ToString()) : null);
            Metric(panel, Reports.MostFrequentSubject, report.MostFrequentSubject);
            Metric(panel, student ? Reports.MostFrequentTeacher : Reports.MostFrequentGroup,
                student ? report.MostFrequentTeacher : report.MostFrequentGroup);
            Metric(panel, Reports.CancelledLessons, report.CancelledLessons.ToString());
            Metric(panel, Reports.ReplacedLessons, report.ReplacedLessons.ToString());
        });

        AddSection(Reports.Personal, panel =>
        {
            Metric(panel, Reports.BusiestPersonalDay, Day(report.BusiestPersonalDay));
            Metric(panel, Reports.MostFrequentEvent, report.MostFrequentEvent);
            Metric(panel, Reports.CancelledEvents, report.CancelledEvents.ToString());
            Metric(panel, Reports.ReplacedEvents, report.ReplacedEvents.ToString());
        });

        AddSection(Reports.Sleep, panel =>
        {
            Metric(panel, Reports.LongestSleep, Day(sleep.Longest));
            Metric(panel, Reports.ShortestSleep, Day(sleep.Shortest));
            Metric(panel, Reports.AverageBedtime, Duration(sleep.AverageStart?.TotalMinutes));
            Metric(panel, Reports.AverageWakeUp, Duration(sleep.AverageEnd?.TotalMinutes));
            Metric(panel, Reports.MetSleepGoal, Number(sleep.MetSleepGoalPercent));
        });

        AddSection(Reports.Homework, panel =>
        {
            Metric(panel, Reports.LongestHomework, Day(homework.Longest));
            Metric(panel, Reports.ShortestHomework, Day(homework.Shortest));
            Metric(panel, Reports.AverageHomeworkStart, Duration(homework.AverageStart?.TotalMinutes));
            Metric(panel, Reports.AverageHomeworkEnd, Duration(homework.AverageEnd?.TotalMinutes));
            Metric(panel, Reports.ExceededHomework, Number(homework.ExceededHomeworkPercent));
        });

        AddSection(Reports.Alarms, panel =>
        {
            var alarms = report.Alarms;
            Metric(panel, Reports.AverageAlarmsPerDay, Number(alarms.AverageAlarmsPerDay));
            Metric(panel, Reports.AverageAlarmsPerWakeUp, Number(alarms.AverageAlarmsPerWakeUp));
            Metric(panel, Reports.Fired, alarms.Fired.ToString());
            Metric(panel, Reports.Missed, alarms.Missed.ToString());
            Metric(panel, Reports.DismissedPercent, Number(alarms.DismissedPercent));
            Metric(panel, Reports.AverageDismissTime, DismissTime(alarms.AverageDismissSeconds));
            Metric(panel, Reports.AverageSnoozes, Number(alarms.AverageSnoozes));
            Metric(panel, Reports.AverageAttempts, Number(alarms.AverageAttempts));
            Metric(panel, Reports.BestGame, alarms.BestGameName);
        });

        AddSection(Reports.Games, panel =>
        {
            if (report.Games.Count == 0) panel.Children.Add(Text(Reports.NoData, 16));
            foreach (var game in report.Games)
            {
                if (panel.Children.Count > 0) panel.Children.Add(Line(2));
                var name = Text(game.Name, 16);
                name.FontAttributes = FontAttributes.Bold;
                panel.Children.Add(name);
                Metric(panel, Reports.Plays, game.Plays.ToString());
                Metric(panel, Reports.Wins, game.Wins.ToString());
                Metric(panel, Reports.Losses, game.Losses.ToString());
                Metric(panel, Reports.WinPercent, Number(game.WinPercent));
                Metric(panel, Reports.BestScore, game.BestScore?.ToString());
                Metric(panel, Reports.AverageScore, Number(game.AverageScore));
                Metric(panel, Reports.WorstScore, game.WorstScore?.ToString());
                Metric(panel, Reports.AlarmPlays, game.AlarmPlays.ToString());
                Metric(panel, Reports.FreePlays, game.FreePlays.ToString());
            }
        });
        Sections.IsVisible = true;
    }
}
