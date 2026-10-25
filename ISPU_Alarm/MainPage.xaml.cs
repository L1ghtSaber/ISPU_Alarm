using ISPU_Alarm.Models;
using ISPU_Alarm.Services;
using Microsoft.Maui.Graphics;

namespace ISPU_Alarm;

public partial class MainPage : ContentPage
{
    private readonly ScheduleService _service = new();
    
    private List<AcademicUnit> _units = new();
    private List<Teacher> _teachers = new();

    private List<Timeslot> _timeslots = new();
    private List<WeekDay> _weekDays = new();
    private List<Lesson> _lessons = new();
    
    private Lesson? _selectedLesson;
    private readonly Dictionary<int, Border> _lessonBorders = new();
    
    private const double ColInfoWidth = 60; // служебные колонки - фиксированы
    private const double HeaderHeight = 32; // строка с днями
    private const double Spacing = 2; // RowSpacing/ColumnSpacing у Grid
    private const double GridPadding = 4; // Padding у Grid (2 с каждой стороны)
    private const double PagePadding = 20; // Padding страницы (10 слева + 10 справа)

    private const double MinDayColWidth = 90;
    private const double MinRowHeight = 110;

    private double _colDayWidth = 120; // стартовое значение
    private double _rowHeight = 120;

    // чтобы не пересчитывать сетку на каждое событие
    private double _lastWidth = -1;
    private double _lastHeight = -1;

    public MainPage()
    {
        InitializeComponent();
        Loaded += async (_, _) => await InitAsync();
    }

    private async Task InitAsync()
    {
        try
        {
            // грузим то, что нужно для отрисовки расписания
            _timeslots = await _service.GetTimeslotsAsync();
            _weekDays = await _service.GetWeekDaysAsync();
            _units = await _service.GetAcademicUnitsAsync();
            _teachers = await _service.GetTeachersAsync();
            
            RbGroup.IsChecked = true;
        }
        catch (Exception ex)
        {
            await DisplayAlert("Error", ex.Message, "OK");
        }
    }

    private void OnWhoChanged(object sender, CheckedChangedEventArgs e)
    {
        if (!e.Value) return;
        if (_units.Count == 0 && _teachers.Count == 0) return;

        ReloadEntities();
    }

    private void ReloadEntities()
    {
        if (RbGroup.IsChecked)
        {
            EntityPicker.Title = "Группа";
            EntityPicker.ItemsSource = _units.Select(u => u.Display).ToList();
        }
        else
        {
            EntityPicker.Title = "Преподаватель";
            EntityPicker.ItemsSource = _teachers.Select(t => t.Name ?? "").ToList();
        }

        int count = EntityPicker.ItemsSource?.Count ?? 0;
        EntityPicker.SelectedIndex = count > 0 ? 0 : -1;
    }

    private async void OnEntityChanged(object sender, EventArgs e) => await ReloadScheduleAsync();

    private async void OnWeekChanged(object sender, CheckedChangedEventArgs e)
    {
        if (!e.Value) return;
        await ReloadScheduleAsync();
    }

    private async void OnRefresh(object sender, EventArgs e) => await ReloadScheduleAsync();
    
    private async Task ReloadScheduleAsync()
    {
        try
        {
            short week = RbWeek1.IsChecked ? (short)1 : (short)2;
            
            int? unitId = null;
            int? teacherId = null;

            var idx = EntityPicker.SelectedIndex;
            if (idx >= 0)
            {
                if (RbGroup.IsChecked && idx < _units.Count)
                    unitId = _units[idx].Id;
                else if (RbTeacher.IsChecked && idx < _teachers.Count)
                    teacherId = _teachers[idx].Id;
            }

            _lessons = await _service.GetLessonsAsync(unitId, teacherId, week);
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

        // две колонки фиксированной ширины
        for (int i = 0; i < 2; i++)
            ScheduleGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = ColInfoWidth });

        // шесть колонок дней
        for (int i = 0; i < 6; i++)
            ScheduleGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = _colDayWidth });

        // первая строка - заголовок, дальше - занятия
        ScheduleGrid.RowDefinitions.Add(new RowDefinition { Height = HeaderHeight });
        for (int s = 0; s < _timeslots.Count; s++)
            ScheduleGrid.RowDefinitions.Add(new RowDefinition { Height = _rowHeight });

        AddHeaderCell(0, 0, "Занятие");
        AddHeaderCell(1, 0, "Время");
        
        for (int d = 0; d < 6; d++)
        {
            string name = d < _weekDays.Count ? _weekDays[d].ShortName : $"Д{d + 1}";
            AddHeaderCell(2 + d, 0, name);
        }
        
        for (int s = 0; s < _timeslots.Count; s++)
        {
            var ts = _timeslots[s];

            AddHeaderCell(0, s + 1, ts.Id.ToString());
            AddHeaderCell(1, s + 1, $"{ts.StartTime:hh\\:mm}\n{ts.EndTime:hh\\:mm}");

            for (int d = 0; d < 6; d++)
            {
                short dayId = (short)(d + 1);
                var lesson = _lessons.FirstOrDefault(l =>
                    l.TimeslotId == ts.Id && l.WeekDayId == dayId);
                
                if (lesson is null) continue;

                var border = CreateLessonCell(lesson);
                Grid.SetRow(border, s + 1);
                Grid.SetColumn(border, 2 + d);
                ScheduleGrid.Children.Add(border);
                _lessonBorders[lesson.Id] = border;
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

    private Border CreateLessonCell(Lesson l)
    {
        var color = KindTransform.ToColor(l.LessonType?.Name);

        var stack = new VerticalStackLayout
        {
            Spacing = 0,
            Padding = 3,
            HorizontalOptions = LayoutOptions.Fill,
            VerticalOptions = LayoutOptions.Fill
        };
        
        var kindText = KindTransform.ToRus(l.LessonType?.Name);
        if (!string.IsNullOrEmpty(kindText))
        {
            stack.Add(new Label
            {
                Text = kindText,
                FontSize = 9,
                FontAttributes = FontAttributes.Italic,
                TextColor = Color.FromArgb("#444444"),
                LineBreakMode = LineBreakMode.WordWrap,
                MaxLines = 2
            });
        }
        
        stack.Add(new Label
        {
            Text = l.Subject?.Name ?? "-",
            FontSize = 11,
            FontAttributes = FontAttributes.Bold,
            TextColor = Colors.Black,
            LineBreakMode = LineBreakMode.TailTruncation,
            MaxLines = 2
        });
        
        stack.Add(new Label
        {
            Text = l.Teacher?.Name ?? "",
            FontSize = 10,
            TextColor = Colors.Black,
            LineBreakMode = LineBreakMode.TailTruncation,
            MaxLines = 1
        });

        stack.Add(new Label
        {
            Text = l.Classroom?.Name ?? "",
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
            ClassId = l.Id.ToString(),
            HorizontalOptions = LayoutOptions.Fill,
            VerticalOptions = LayoutOptions.Fill
        };
        
        var tap = new TapGestureRecognizer();
        tap.Tapped += (_, _) => SelectLesson(l);
        border.GestureRecognizers.Add(tap);

        return border;
    }

    private void SelectLesson(Lesson l)
    {
        if (_selectedLesson is not null && _lessonBorders.TryGetValue(_selectedLesson.Id, out var oldB))
            oldB.Stroke = Colors.Transparent;

        _selectedLesson = l;
        
        if (_lessonBorders.TryGetValue(l.Id, out var b))
            b.Stroke = Colors.Black;

        UpdateButtons();
    }

    private void UpdateButtons()
    {
        bool has = _selectedLesson is not null;
        BtnEdit.IsEnabled = has;
        BtnDelete.IsEnabled = has;
    }

    private int? CurrentLockedTeacherId()
    {
        if (!RbTeacher.IsChecked) return null;
        var idx = EntityPicker.SelectedIndex;
        return idx >= 0 && idx < _teachers.Count ? _teachers[idx].Id : null;
    }

    private int? CurrentLockedUnitId()
    {
        if (!RbGroup.IsChecked) return null;
        var idx = EntityPicker.SelectedIndex;
        return idx >= 0 && idx < _units.Count ? _units[idx].Id : null;
    }

    private short CurrentWeekNumber()
        => RbWeek1.IsChecked ? (short)1 : (short)2;

    private async void OnAdd(object sender, EventArgs e)
    {
        // открываем диалог добавления, передаём текущие фильтры для блокировки
        var dialog = new LessonEditPage(
            _service,
            lesson: null,
            lockTeacherId: CurrentLockedTeacherId(),
            lockUnitId: CurrentLockedUnitId(),
            lockWeekNumber: CurrentWeekNumber());

        await Navigation.PushModalAsync(dialog);
        await ReloadScheduleAsync();
    }
    
    private async void OnProc(object? sender, EventArgs e)
    {
        // List<(string Teacher, int Count)> r = await _service.GetTeacherWorkloadAsync();
        //
        // string s = "";
        // foreach (var v in r)
        // {
        //     s += v.Teacher + ": " + v.Count + "\n";
        // }
        
        List<ScheduleService.DTO_WD_TS> lessons = await _service.GetLessonsByDay();
        string s = "";
        foreach (var v in lessons)
        {
            s += v.WD + ", " + v.TS+ " : " + v.Subject + "\n";
        }

        ((Label) FindByName("procname")).Text = s; 
    }

    private async void OnEdit(object sender, EventArgs e)
    {
        if (_selectedLesson is null) return;

        // то же самое, но передаём существующее занятие
        var dialog = new LessonEditPage(
            _service,
            lesson: _selectedLesson,
            lockTeacherId: CurrentLockedTeacherId(),
            lockUnitId: CurrentLockedUnitId(),
            lockWeekNumber: CurrentWeekNumber());

        await Navigation.PushModalAsync(dialog);
        await ReloadScheduleAsync();
    }

    private async void OnDelete(object sender, EventArgs e)
    {
        if (_selectedLesson is null) return;
        
        bool ok = await DisplayAlert("Удаление",
            $"Удалить занятие «{_selectedLesson.Subject?.Name}»?", "Да", "Нет");
        if (!ok) return;

        try
        {
            await _service.DeleteLessonAsync(_selectedLesson.Id);
            _selectedLesson = null;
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

        // пропуск мелких изменений
        if (Math.Abs(width - _lastWidth) < 0.5 && Math.Abs(height - _lastHeight) < 0.5)
            return;
        _lastWidth = width;
        _lastHeight = height;

        RecalculateCellSize(width, height);
        
        if (_timeslots.Count > 0) BuildScheduleGrid();
    }

    private void RecalculateCellSize(double pageWidth, double pageHeight)
    {
        double gridWidth = pageWidth - PagePadding - GridPadding - 2 * ColInfoWidth - 7 * Spacing;

        _colDayWidth = Math.Max(MinDayColWidth, gridWidth / 6.0);
        
        double scrollHeight = ScheduleScroll.Height;
        if (scrollHeight <= 0)
            scrollHeight = pageHeight * 0.6;

        double gridHeight = scrollHeight - GridPadding - HeaderHeight - _timeslots.Count * Spacing;
        
        int rows = Math.Max(1, _timeslots.Count);
        _rowHeight = Math.Max(MinRowHeight, gridHeight / rows);
    }


}