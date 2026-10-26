using ISPU_Alarm.LayerBusinessLogic.Helpers;
using ISPU_Alarm.LayerBusinessLogic.Models;
using ISPU_Alarm.LayerBusinessLogic.Services;
using ISPU_Alarm.LayerPresentation.ViewModels;

namespace ISPU_Alarm;

public partial class LessonEditPage : ContentPage
{
    private readonly LessonEditViewModel _viewModel;

    public LessonEditPage(
        ScheduleService service,
        Lesson? lesson,
        int? lockTeacherId = null,
        int? lockUnitId = null,
        short? lockWeekNumber = null)
    {
        InitializeComponent();
        _viewModel = new LessonEditViewModel(service, lesson, lockTeacherId, lockUnitId, lockWeekNumber);

        Header.Text = lesson is null ? "Новое занятие" : $"Занятие #{lesson.Id}";
        Loaded += async (_, _) => await InitAsync();
    }

    private async Task InitAsync()
    {
        await _viewModel.InitializeAsync();

        SubjectPicker.ItemsSource = _viewModel.Subjects.Select(s => s.Name).ToList();
        TeacherPicker.ItemsSource = _viewModel.Teachers.Select(t => t.Name ?? "").ToList();
        ClassroomPicker.ItemsSource = _viewModel.Classrooms.Select(c => c.Name).ToList();
        LessonTypePicker.ItemsSource = _viewModel.Types.Select(t =>
            LessonTypeLocalizer.ToDisplay(LessonTypeNormalizer.Parse(t.Name))).ToList();
        WeekDayPicker.ItemsSource = _viewModel.Days.Select(d => d.Name).ToList();
        TimeslotPicker.ItemsSource = _viewModel.Slots
            .Select(s => $"{s.StartTime:hh\\:mm}–{s.EndTime:hh\\:mm}").ToList();
        WeekNumberPicker.ItemsSource = new List<string> { "1", "2" };
        UnitPicker.ItemsSource = _viewModel.Units.Select(u => u.Display).ToList();

        SubjectPicker.SelectedIndex = _viewModel.SelectedSubjectIndex;
        TeacherPicker.SelectedIndex = _viewModel.SelectedTeacherIndex;
        ClassroomPicker.SelectedIndex = _viewModel.SelectedClassroomIndex;
        LessonTypePicker.SelectedIndex = _viewModel.SelectedLessonTypeIndex;
        WeekDayPicker.SelectedIndex = _viewModel.SelectedWeekDayIndex;
        TimeslotPicker.SelectedIndex = _viewModel.SelectedTimeslotIndex;
        WeekNumberPicker.SelectedIndex = _viewModel.SelectedWeekNumberIndex;
        UnitPicker.SelectedIndex = _viewModel.SelectedUnitIndex;

        if (_viewModel.IsTeacherLocked)
            TeacherPicker.IsEnabled = false;
        if (_viewModel.IsUnitLocked)
            UnitPicker.IsEnabled = false;
        if (_viewModel.IsWeekNumberLocked)
            WeekNumberPicker.IsEnabled = false;
    }

    private async void OnSave(object sender, EventArgs e)
    {
        try
        {
            _viewModel.SelectedSubjectIndex = SubjectPicker.SelectedIndex;
            _viewModel.SelectedTeacherIndex = TeacherPicker.SelectedIndex;
            _viewModel.SelectedClassroomIndex = ClassroomPicker.SelectedIndex;
            _viewModel.SelectedLessonTypeIndex = LessonTypePicker.SelectedIndex;
            _viewModel.SelectedWeekDayIndex = WeekDayPicker.SelectedIndex;
            _viewModel.SelectedTimeslotIndex = TimeslotPicker.SelectedIndex;
            _viewModel.SelectedWeekNumberIndex = WeekNumberPicker.SelectedIndex;
            _viewModel.SelectedUnitIndex = UnitPicker.SelectedIndex;

            await _viewModel.SaveAsync();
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