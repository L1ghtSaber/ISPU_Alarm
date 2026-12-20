using ISPU_Alarm.AppCore.Helpers;
using ISPU_Alarm.AppCore.Interfaces.DTO;
using ISPU_Alarm.AppCore.Interfaces.Services;
using ISPU_Alarm.PL.Helpers;
using ISPU_Alarm.PL.ViewModels;
using Microsoft.Maui.Graphics;

namespace ISPU_Alarm.PL.Views;

public partial class MainPage : ContentPage
{
    private readonly MainViewModel _viewModel;
    private readonly IScheduleService _scheduleService;
    private readonly IScheduleReferenceService _references;
    private readonly IScheduleDownloadService _downloads;
    private readonly IQuestionnaireService _questionnaireService;
    private readonly IReportsService _reportsService;
    private readonly Dictionary<int, Border> _lessonBorders = new();

    private const double ColInfoWidth = 60;
    private const double HeaderHeight = 32;
    private const double Spacing = 2;
    private const double GridPadding = 4;
    private const double PagePadding = 20;
    private const double MinDayColWidth = 90;
    private const double MinRowHeight = 120;

    private double _colDayWidth = 120;
    private double _rowHeight = 120;
    private double _lastWidth = -1;
    private double _lastHeight = -1;

    private bool _suppressWhoChange;
    private bool _initialized;

    public MainPage(
        IScheduleService scheduleService,
        IScheduleReferenceService references,
        IScheduleDownloadService downloads,
        IQuestionnaireService questionnaireService,
        IReportsService reportsService)
    {
        InitializeComponent();
        _scheduleService = scheduleService;
        _references = references;
        _downloads = downloads;
        _questionnaireService = questionnaireService;
        _reportsService = reportsService;
        _viewModel = new MainViewModel(scheduleService, references, questionnaireService);
        Loaded += async (_, _) =>
        {
            if (_initialized) return;
            _initialized = true;
            await InitAsync();
        };
    }

    private async void OnDownload(object sender, EventArgs e)
    {
        if (!DownloadButton.IsEnabled) return;
        DownloadButton.IsEnabled = false;
        try
        {
            var progress = new Progress<string>(value => DownloadButton.Text = value);
            var result = await Task.Run(() => _downloads.DownloadAllAsync(progress));
            var summary = _downloads.InspectDownload(result);
            if (summary.LessonCount == 0) throw new InvalidOperationException("Нет занятий с пригодными данными.");
            bool accepted = false;
            if (summary.IsPartial)
            {
                accepted = await DisplayAlert("Неполное расписание",
                    "Заменить данные обновлённых страниц, включая локальные правки? Нераспознанные занятия сохранятся исходным текстом.", "Да", "Нет");
                if (!accepted) return;
            }
            await _downloads.SaveDownloadAsync(result, accepted);
            await InitAsync();
            await DisplayAlert("Расписание", $"Страниц: {summary.PageCount}. Занятий: {summary.LessonCount}.", "OK");
        }
        catch (Exception ex)
        {
            await DisplayAlert("Ошибка загрузки", ex.Message, "OK");
        }
        finally
        {
            DownloadButton.Text = "Загрузить расписание";
            DownloadButton.IsEnabled = true;
        }
    }

    private async Task InitAsync()
    {
        try
        {
            await _viewModel.InitializeAsync();

            _suppressWhoChange = true;
            if (_viewModel.IsGroupSelected) RbGroup.IsChecked = true;
            else RbTeacher.IsChecked = true;
            ReloadEntities();
            _suppressWhoChange = false;
            await ReloadScheduleAsync();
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
        EntityPicker.SelectedIndex = _viewModel.SelectedEntityIndex >= 0
                                     && _viewModel.SelectedEntityIndex < count
            ? _viewModel.SelectedEntityIndex
            : (count > 0 ? 0 : -1);
    }

    private void OnWhoChanged(object sender, CheckedChangedEventArgs e)
    {
        if (_viewModel is null || !_initialized || !e.Value || _suppressWhoChange) return;
        if (_viewModel.Units.Count == 0 && _viewModel.Teachers.Count == 0) return;

        _viewModel.IsGroupSelected = RbGroup.IsChecked;
        _viewModel.SelectedEntityIndex = 0; // пользователь сам переключил — сбрасываем на первый
        _suppressWhoChange = true;
        ReloadEntities();
        _suppressWhoChange = false;
        _ = ReloadScheduleAsync();
    }

    private async void OnEntityChanged(object sender, EventArgs e)
    {
        if (_viewModel is null || !_initialized || _suppressWhoChange) return;
        _viewModel.SelectedEntityIndex = EntityPicker.SelectedIndex;
        await ReloadScheduleAsync();
    }

    private async void OnWeekChanged(object sender, CheckedChangedEventArgs e)
    {
        if (_viewModel is null || !_initialized || _suppressWhoChange || !e.Value) return;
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
        if (_lastWidth > 0 && _lastHeight > 0)
            RecalculateCellSize(_lastWidth, _lastHeight);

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

        // Сначала создаём все ячейки, затем определяем высоту строк.
        var rowCounts = new int[_viewModel.Timeslots.Count];
        var rowHeights = new double[_viewModel.Timeslots.Count];

        for (int s = 0; s < _viewModel.Timeslots.Count; s++)
        {
            var ts = _viewModel.Timeslots[s];
            rowCounts[s] = 1;
            rowHeights[s] = _rowHeight;

            AddHeaderCell(0, s + 1, ts.Id.ToString());
            AddHeaderCell(1, s + 1, $"{ts.StartTime:hh\\:mm}\n{ts.EndTime:hh\\:mm}");

            for (int d = 0; d < 6; d++)
            {
                short dayId = (short)(d + 1);
                var lessonsInCell = _viewModel.Lessons
                    .Where(l => l.TimeslotId == ts.Id && l.WeekDayId == dayId)
                    .OrderBy(l => l.Id)
                    .ToList();

                if (lessonsInCell.Count == 0) continue;

                rowCounts[s] = Math.Max(rowCounts[s], lessonsInCell.Count);
                var cell = new Grid { RowSpacing = 0 };
                Grid.SetRow(cell, s + 1);
                Grid.SetColumn(cell, 2 + d);
                ScheduleGrid.Children.Add(cell);

                foreach (var lesson in lessonsInCell)
                {
                    if (cell.RowDefinitions.Count > 0)
                    {
                        int dividerRow = cell.RowDefinitions.Count;
                        cell.RowDefinitions.Add(new RowDefinition { Height = 2 });
                        var divider = new GraphicsView
                        {
                            Drawable = new DashedDivider(),
                            InputTransparent = true
                        };
                        Grid.SetRow(divider, dividerRow);
                        cell.Children.Add(divider);
                    }

                    int row = cell.RowDefinitions.Count;
                    cell.RowDefinitions.Add(new RowDefinition { Height = GridLength.Star });
                    var border = CreateLessonCell(lesson);
                    Grid.SetRow(border, row);
                    cell.Children.Add(border);
                    _lessonBorders[lesson.Id] = border;

                    // Дополнительное место для длинных примечаний и списков.
                    var desired = ((Microsoft.Maui.IView)border).Measure(_colDayWidth, double.PositiveInfinity);
                    if (double.IsFinite(desired.Height))
                        rowHeights[s] = Math.Max(rowHeights[s], Math.Ceiling(desired.Height) + 2);
                }
            }
        }

        for (int s = 0; s < rowCounts.Length; s++)
            ScheduleGrid.RowDefinitions[s + 1].Height = rowHeights[s] * rowCounts[s];

        if (_viewModel.SelectedLesson is not null &&
            _lessonBorders.TryGetValue(_viewModel.SelectedLesson.Id, out var selected))
            selected.Stroke = Colors.Black;
    }

    private sealed class DashedDivider : IDrawable
    {
        public void Draw(ICanvas canvas, RectF dirtyRect)
        {
            canvas.StrokeColor = Colors.Gray;
            canvas.StrokeSize = 1;
            canvas.StrokeDashPattern = new float[] { 4, 3 };
            float y = dirtyRect.Y + dirtyRect.Height / 2;
            canvas.DrawLine(dirtyRect.Left, y, dirtyRect.Right, y);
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

    private Border CreateLessonCell(LessonDto lesson)
    {
        var color = LessonTypeColorizer.ToColor(lesson.NormalizedType);

        var stack = new VerticalStackLayout
        {
            Spacing = 0,
            Padding = 3,
            HorizontalOptions = LayoutOptions.Fill,
            VerticalOptions = LayoutOptions.Fill
        };

        if (!string.IsNullOrWhiteSpace(lesson.Note))
        {
            stack.Add(new Label
            {
                Text = $"({lesson.Note})",
                FontSize = 10,
                FontAttributes = FontAttributes.Italic,
                TextColor = Colors.Black,
                LineBreakMode = LineBreakMode.WordWrap
            });
        }

        var typeText = LessonTypeLocalizer.ToDisplay(lesson.NormalizedType);
        if (!string.IsNullOrEmpty(typeText))
        {
            stack.Add(new Label
            {
                Text = typeText,
                FontSize = 9,
                FontAttributes = FontAttributes.Italic,
                TextColor = Color.FromArgb("#444444"),
                LineBreakMode = LineBreakMode.WordWrap
            });
        }

        stack.Add(new Label
        {
            Text = lesson.SubjectName ?? "-",
            FontSize = 11,
            FontAttributes = FontAttributes.Bold,
            TextColor = Colors.Black,
            LineBreakMode = LineBreakMode.WordWrap
        });

        if (!_viewModel.IsGroupSelected && !string.IsNullOrWhiteSpace(lesson.AcademicUnitDisplay))
        {
            stack.Add(new Label
            {
                Text = lesson.AcademicUnitDisplay,
                FontSize = 10,
                TextColor = Colors.Black,
                LineBreakMode = LineBreakMode.WordWrap
            });
        }

        stack.Add(new Label
        {
            Text = ToListText(lesson.TeacherName),
            FontSize = 10,
            TextColor = Colors.Black,
            LineBreakMode = LineBreakMode.WordWrap
        });

        stack.Add(new Label
        {
            Text = ToListText(lesson.ClassroomName),
            FontSize = 10,
            FontAttributes = FontAttributes.Italic,
            TextColor = Colors.Black,
            LineBreakMode = LineBreakMode.WordWrap
        });

        var border = new Border
        {
            BackgroundColor = color,
            Stroke = Colors.Transparent,
            StrokeThickness = 2,
            Padding = 0,
            Content = stack,
            ClassId = lesson.Id.ToString(),
            HorizontalOptions = LayoutOptions.Fill,
            VerticalOptions = LayoutOptions.Fill
        };

        var tap = new TapGestureRecognizer();
        tap.Tapped += (_, _) => SelectLesson(lesson);
        border.GestureRecognizers.Add(tap);

        return border;
    }

    private static string ToListText(string? value)
    {
        if (string.IsNullOrWhiteSpace(value)) return "";

        var parts = new List<string>();
        int depth = 0;
        int start = 0;
        for (int i = 0; i < value.Length; i++)
        {
            if (value[i] == '(') depth++;
            else if (value[i] == ')') depth = Math.Max(0, depth - 1);
            else if (depth == 0 && (value[i] == ',' || value[i] == ';'))
            {
                parts.Add(value[start..i].Trim());
                start = i + 1;
            }
        }
        parts.Add(value[start..].Trim());
        return string.Join("\n", parts.Where(p => p.Length > 0).Distinct());
    }

    private void SelectLesson(LessonDto l)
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
            _scheduleService,
            _references,
            lesson: null,
            lockTeacherId: _viewModel.CurrentLockedTeacherId(),
            lockUnitId: _viewModel.CurrentLockedUnitId(),
            lockWeekNumber: _viewModel.SelectedWeek);

        dialog.Saved += async (_, _) => await ReloadScheduleAsync();
        await Navigation.PushModalAsync(dialog);
    }

    private async void OnEdit(object sender, EventArgs e)
    {
        if (_viewModel.SelectedLesson is null) return;

        var dialog = new LessonEditPage(
            _scheduleService,
            _references,
            lesson: _viewModel.SelectedLesson,
            lockTeacherId: _viewModel.CurrentLockedTeacherId(),
            lockUnitId: _viewModel.CurrentLockedUnitId(),
            lockWeekNumber: _viewModel.SelectedWeek);

        dialog.Saved += async (_, _) => await ReloadScheduleAsync();
        await Navigation.PushModalAsync(dialog);
    }

    private async void OnDelete(object sender, EventArgs e)
    {
        if (_viewModel.SelectedLesson is null) return;

        bool ok = await DisplayAlert("Удаление",
            $"Удалить занятие «{_viewModel.SelectedLesson.SubjectName}»?", "Да", "Нет");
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

        if (_viewModel is null || ScheduleScroll is null || width <= 0 || height <= 0) return;

        if (Math.Abs(width - _lastWidth) < 0.5 && Math.Abs(height - _lastHeight) < 0.5)
            return;
        _lastWidth = width;
        _lastHeight = height;

        RecalculateCellSize(width, height);

        if (_viewModel is not null && _viewModel.Timeslots.Count > 0) BuildScheduleGrid();
    }

    private void RecalculateCellSize(double pageWidth, double pageHeight)
    {
        double gridWidth = pageWidth - PagePadding - GridPadding - 2 * ColInfoWidth - 7 * Spacing;
        _colDayWidth = Math.Max(MinDayColWidth, gridWidth / 6.0);

        double scrollHeight = ScheduleScroll.Height;
        if (scrollHeight <= 0)
            scrollHeight = pageHeight * 0.6;

        double gridHeight = scrollHeight - GridPadding - HeaderHeight - (_viewModel?.Timeslots.Count ?? 0) * Spacing;
        int rows = Math.Max(1, _viewModel?.Timeslots.Count ?? 0);
        _rowHeight = Math.Max(MinRowHeight, gridHeight / rows);
    }

    private async void OnQuestionnaire(object sender, EventArgs e)
    {
        var page = new ContentPage
        {
            Title = "Анкета",
            SafeAreaEdges = Microsoft.Maui.SafeAreaEdges.All
        };
        page.SetDynamicResource(VisualElement.BackgroundColorProperty, "UiBackground");
        var questionnaire = new QuestionnairePage(
            new QuestionnaireViewModel(_questionnaireService, _references), page);
        page.Content = questionnaire;
        bool initialized = false;
        page.Appearing += async (_, _) =>
        {
            if (initialized || questionnaire.Busy) return;
            try
            {
                await questionnaire.InitializeAsync();
                initialized = true;
            }
            catch (Exception ex) { await page.DisplayAlertAsync("Ошибка", ex.Message, "ОК"); }
        };
        page.Disappearing += async (_, _) =>
        {
            await _viewModel.InitializeAsync();
            _suppressWhoChange = true;
            if (_viewModel.IsGroupSelected) RbGroup.IsChecked = true;
            else RbTeacher.IsChecked = true;
            ReloadEntities();
            _suppressWhoChange = false;
            await ReloadScheduleAsync();
        };

        await Navigation.PushModalAsync(page);
    }

    private async void OnReports(object sender, EventArgs e)
    {
        await Navigation.PushModalAsync(new ReportsPage(_reportsService, _viewModel.SelectedWeek));
    }
}
