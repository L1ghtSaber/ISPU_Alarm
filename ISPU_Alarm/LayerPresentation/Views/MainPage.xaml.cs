using ISPU_Alarm.LayerBusinessLogic.Helpers;
using ISPU_Alarm.LayerBusinessLogic.Models;
using ISPU_Alarm.LayerBusinessLogic.Services;
using ISPU_Alarm.LayerPresentation.Helpers;
using ISPU_Alarm.LayerPresentation.ViewModels;
using Microsoft.Maui.Graphics;

namespace ISPU_Alarm;

public partial class MainPage : ContentPage
{
    private readonly MainViewModel _viewModel;
    private readonly Dictionary<int, Border> _lessonBorders = new();

    private const double ColInfoWidth = 60;
    private const double HeaderHeight = 32;
    private const double Spacing = 2;
    private const double GridPadding = 4;
    private const double PagePadding = 20;
    private const double MinDayColWidth = 90;
    private const double MinRowHeight = 110;

    private double _colDayWidth = 120;
    private double _rowHeight = 120;
    private double _lastWidth = -1;
    private double _lastHeight = -1;

    public MainPage()
    {
        InitializeComponent();
        var service = MauiProgram.Services.GetRequiredService<ScheduleService>();
        _viewModel = new MainViewModel(service);
        Loaded += async (_, _) => await InitAsync();
    }

    private async Task InitAsync()
    {
        try
        {
            await _viewModel.InitializeAsync();
            RbGroup.IsChecked = true;
            ReloadEntities();
        }
        catch (Exception ex)
        {
            await DisplayAlert("Error", ex.Message, "OK");
        }
    }

    private void ReloadEntities()
    {
        if (RbGroup.IsChecked)
        {
            EntityPicker.Title = "Группа";
            EntityPicker.ItemsSource = _viewModel.Units.Select(u => u.Display).ToList();
        }
        else
        {
            EntityPicker.Title = "Преподаватель";
            EntityPicker.ItemsSource = _viewModel.Teachers.Select(t => t.Name ?? "").ToList();
        }

        int count = EntityPicker.ItemsSource?.Count ?? 0;
        EntityPicker.SelectedIndex = count > 0 ? 0 : -1;
    }

    private void OnWhoChanged(object sender, CheckedChangedEventArgs e)
    {
        if (!e.Value) return;
        if (_viewModel.Units.Count == 0 && _viewModel.Teachers.Count == 0) return;
        ReloadEntities();
    }

    private async void OnEntityChanged(object sender, EventArgs e)
    {
        _viewModel.SelectedEntityIndex = EntityPicker.SelectedIndex;
        await ReloadScheduleAsync();
    }

    private async void OnWeekChanged(object sender, CheckedChangedEventArgs e)
    {
        if (!e.Value) return;
        _viewModel.SelectedWeek = RbWeek1.IsChecked ? (short)1 : (short)2;
        await ReloadScheduleAsync();
    }

    private async void OnRefresh(object sender, EventArgs e) => await ReloadScheduleAsync();

    private async Task ReloadScheduleAsync()
    {
        try
        {
            _viewModel.IsGroupSelected = RbGroup.IsChecked;
            _viewModel.SelectedEntityIndex = EntityPicker.SelectedIndex;
            _viewModel.SelectedWeek = RbWeek1.IsChecked ? (short)1 : (short)2;
            await _viewModel.ReloadScheduleAsync();
            BuildScheduleGrid();
            UpdateButtons();
        }
        catch (Exception ex)
        {
            await DisplayAlert("Error", ex.Message, "OK");
        }
    }

    private void BuildScheduleGrid()
    {
        ScheduleGrid.Children.Clear();
        ScheduleGrid.RowDefinitions.Clear();
        ScheduleGrid.ColumnDefinitions.Clear();
        _lessonBorders.Clear();

        for (int i = 0; i < 2; i++)
            ScheduleGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = ColInfoWidth });

        for (int i = 0; i < 6; i++)
            ScheduleGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = _colDayWidth });

        ScheduleGrid.RowDefinitions.Add(new RowDefinition { Height = HeaderHeight });
        for (int s = 0; s < _viewModel.Timeslots.Count; s++)
            ScheduleGrid.RowDefinitions.Add(new RowDefinition { Height = _rowHeight });

        AddHeaderCell(0, 0, "Занятие");
        AddHeaderCell(1, 0, "Время");

        for (int d = 0; d < 6; d++)
        {
            string name = d < _viewModel.WeekDays.Count ? _viewModel.WeekDays[d].ShortName : $"Д{d + 1}";
            AddHeaderCell(2 + d, 0, name);
        }

        for (int s = 0; s < _viewModel.Timeslots.Count; s++)
        {
            var ts = _viewModel.Timeslots[s];

            AddHeaderCell(0, s + 1, ts.Id.ToString());
            AddHeaderCell(1, s + 1, $"{ts.StartTime:hh\\:mm}\n{ts.EndTime:hh\\:mm}");

            for (int d = 0; d < 6; d++)
            {
                short dayId = (short)(d + 1);
                var lessonsInCell = _viewModel.Lessons
                    .Where(l => l.TimeslotId == ts.Id && l.WeekDayId == dayId)
                    .ToList();

                if (lessonsInCell.Count == 0) continue;

                var border = CreateLessonCell(lessonsInCell);
                Grid.SetRow(border, s + 1);
                Grid.SetColumn(border, 2 + d);
                ScheduleGrid.Children.Add(border);
                
                _lessonBorders[lessonsInCell[0].Id] = border;
            }
        }
    }

    private void AddHeaderCell(int col, int row, string text)
    {
        var lbl = new Label
        {
            Text = text,
            FontAttributes = FontAttributes.Bold,
            FontSize = 12,
            HorizontalOptions = LayoutOptions.Fill,
            VerticalOptions = LayoutOptions.Fill,
            HorizontalTextAlignment = TextAlignment.Center,
            VerticalTextAlignment = TextAlignment.Center,
            TextColor = Colors.Black,
            BackgroundColor = Color.FromArgb("#DDDDDD"),
            Padding = new Thickness(4),
            LineBreakMode = LineBreakMode.WordWrap
        };
        Grid.SetRow(lbl, row);
        Grid.SetColumn(lbl, col);
        ScheduleGrid.Children.Add(lbl);
    }

    private Border CreateLessonCell(List<Lesson> lessons)
    {
        // образец для типа, предмета и аудитории
        var first = lessons[0];
        
        bool showGroups = !_viewModel.IsGroupSelected;

        var color = LessonTypeColorizer.ToColor(LessonTypeNormalizer.Parse(first.LessonType?.Name));

        var stack = new VerticalStackLayout
        {
            Spacing = 0,
            Padding = 3,
            HorizontalOptions = LayoutOptions.Fill,
            VerticalOptions = LayoutOptions.Fill
        };

        var typeText = LessonTypeLocalizer.ToDisplay(LessonTypeNormalizer.Parse(first.LessonType?.Name));
        if (!string.IsNullOrEmpty(typeText))
        {
            stack.Add(new Label
            {
                Text = typeText,
                FontSize = 9,
                FontAttributes = FontAttributes.Italic,
                TextColor = Color.FromArgb("#444444"),
                LineBreakMode = LineBreakMode.WordWrap,
                MaxLines = 2
            });
        }

        stack.Add(new Label
        {
            Text = first.Subject?.Name ?? "-",
            FontSize = 11,
            FontAttributes = FontAttributes.Bold,
            TextColor = Colors.Black,
            LineBreakMode = LineBreakMode.TailTruncation,
            MaxLines = 2
        });

        // либо группы через запятую, либо имя преподавателя
        string secondLine = showGroups
            ? string.Join(", ", lessons
                .Select(x => x.AcademicUnit?.Display)
                .Where(x => !string.IsNullOrWhiteSpace(x))
                .Distinct())
            : (first.Teacher?.Name ?? "");

        stack.Add(new Label
        {
            Text = secondLine,
            FontSize = 10,
            TextColor = Colors.Black,
            LineBreakMode = LineBreakMode.WordWrap,
            MaxLines = 2
        });

        stack.Add(new Label
        {
            Text = first.Classroom?.Name ?? "",
            FontSize = 10,
            FontAttributes = FontAttributes.Italic,
            TextColor = Colors.Black,
            LineBreakMode = LineBreakMode.TailTruncation,
            MaxLines = 1
        });

        var border = new Border
        {
            BackgroundColor = color,
            Stroke = Colors.Transparent,
            StrokeThickness = 2,
            Padding = 0,
            Content = stack,
            ClassId = first.Id.ToString(),
            HorizontalOptions = LayoutOptions.Fill,
            VerticalOptions = LayoutOptions.Fill
        };

        var tap = new TapGestureRecognizer();
        tap.Tapped += (_, _) => SelectLesson(first);
        border.GestureRecognizers.Add(tap);

        return border;
    }

    private void SelectLesson(Lesson l)
    {
        if (_viewModel.SelectedLesson is not null &&
            _lessonBorders.TryGetValue(_viewModel.SelectedLesson.Id, out var oldB))
            oldB.Stroke = Colors.Transparent;

        _viewModel.SelectedLesson = l;

        if (_lessonBorders.TryGetValue(l.Id, out var b))
            b.Stroke = Colors.Black;

        UpdateButtons();
    }

    private void UpdateButtons()
    {
        bool has = _viewModel.SelectedLesson is not null;
        BtnEdit.IsEnabled = has;
        BtnDelete.IsEnabled = has;
    }

    private async void OnAdd(object sender, EventArgs e)
    {
        var dialog = new LessonEditPage(
            _viewModel.GetService(),
            lesson: null,
            lockTeacherId: _viewModel.CurrentLockedTeacherId(),
            lockUnitId: _viewModel.CurrentLockedUnitId(),
            lockWeekNumber: _viewModel.SelectedWeek);

        await Navigation.PushModalAsync(dialog);
        await ReloadScheduleAsync();
    }

    private async void OnEdit(object sender, EventArgs e)
    {
        if (_viewModel.SelectedLesson is null) return;

        var dialog = new LessonEditPage(
            _viewModel.GetService(),
            lesson: _viewModel.SelectedLesson,
            lockTeacherId: _viewModel.CurrentLockedTeacherId(),
            lockUnitId: _viewModel.CurrentLockedUnitId(),
            lockWeekNumber: _viewModel.SelectedWeek);

        await Navigation.PushModalAsync(dialog);
        await ReloadScheduleAsync();
    }

    private async void OnDelete(object sender, EventArgs e)
    {
        if (_viewModel.SelectedLesson is null) return;

        bool ok = await DisplayAlert("Удаление",
            $"Удалить занятие «{_viewModel.SelectedLesson.Subject?.Name}»?", "Да", "Нет");
        if (!ok) return;

        try
        {
            await _viewModel.GetService().DeleteLessonAsync(_viewModel.SelectedLesson.Id);
            _viewModel.SelectedLesson = null;
            await ReloadScheduleAsync();
        }
        catch (Exception ex)
        {
            await DisplayAlert("Error", ex.Message, "OK");
        }
    }

    protected override void OnSizeAllocated(double width, double height)
    {
        base.OnSizeAllocated(width, height);

        if (width <= 0 || height <= 0) return;

        if (Math.Abs(width - _lastWidth) < 0.5 && Math.Abs(height - _lastHeight) < 0.5)
            return;
        _lastWidth = width;
        _lastHeight = height;

        RecalculateCellSize(width, height);

        if (_viewModel.Timeslots.Count > 0) BuildScheduleGrid();
    }

    private void RecalculateCellSize(double pageWidth, double pageHeight)
    {
        double gridWidth = pageWidth - PagePadding - GridPadding - 2 * ColInfoWidth - 7 * Spacing;
        _colDayWidth = Math.Max(MinDayColWidth, gridWidth / 6.0);

        double scrollHeight = ScheduleScroll.Height;
        if (scrollHeight <= 0)
            scrollHeight = pageHeight * 0.6;

        double gridHeight = scrollHeight - GridPadding - HeaderHeight - _viewModel.Timeslots.Count * Spacing;
        int rows = Math.Max(1, _viewModel.Timeslots.Count);
        _rowHeight = Math.Max(MinRowHeight, gridHeight / rows);
    }
}