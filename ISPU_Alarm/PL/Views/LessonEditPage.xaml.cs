using ISPU_Alarm.AppCore.Helpers;
using ISPU_Alarm.AppCore.Interfaces.DTO;
using ISPU_Alarm.AppCore.Interfaces.Services;
using ISPU_Alarm.PL.ViewModels;

namespace ISPU_Alarm.PL.Views;

public partial class LessonEditPage : ContentPage
{
    private readonly LessonEditViewModel _viewModel;
    private bool _initialized;

    public event EventHandler? Saved;
    
    public LessonEditPage(
        IScheduleService service,
        LessonDto? lesson,
        int? lockTeacherId = null,
        int? lockUnitId = null,
        short? lockWeekNumber = null)
    {
        InitializeComponent();
        _viewModel = new LessonEditViewModel(service, lesson, lockTeacherId, lockUnitId, lockWeekNumber);

        Header.Text = lesson is null ? "Новое занятие" : $"Занятие #{lesson.Id}";
        Loaded += async (_, _) =>
        {
            if (_initialized) return;
            try
            {
                await InitAsync();
                _initialized = true;
                SaveButton.IsEnabled = true;
            }
            catch (Exception ex)
            {
                await DisplayAlert("Error", ex.Message, "OK");
            }
        };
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
        TeacherPicker.SelectedIndex = -1;
        ClassroomPicker.SelectedIndex = -1;
        NoteEditor.Text = _viewModel.Working.Note;
        UpdateSelectedLists();
        LessonTypePicker.SelectedIndex = _viewModel.SelectedLessonTypeIndex;
        WeekDayPicker.SelectedIndex = _viewModel.SelectedWeekDayIndex;
        TimeslotPicker.SelectedIndex = _viewModel.SelectedTimeslotIndex;
        WeekNumberPicker.SelectedIndex = _viewModel.SelectedWeekNumberIndex;
        UnitPicker.SelectedIndex = _viewModel.SelectedUnitIndex;

        if (_viewModel.IsUnitLocked)
            UnitPicker.IsEnabled = false;
        if (_viewModel.IsWeekNumberLocked)
            WeekNumberPicker.IsEnabled = false;
    }

    private void UpdateSelectedLists()
    {
        SelectedTeachersLabel.Text = string.Join("\n", _viewModel.Teachers
            .Where(t => _viewModel.SelectedTeacherIds.Contains(t.Id))
            .Select(t => t.Name));
        SelectedClassroomsLabel.Text = string.Join("\n", _viewModel.Classrooms
            .Where(c => _viewModel.SelectedClassroomIds.Contains(c.Id))
            .Select(c => c.Name));
    }

    private void OnAddTeacher(object sender, EventArgs e)
    {
        int index = TeacherPicker.SelectedIndex;
        if (index < 0 || index >= _viewModel.Teachers.Count) return;
        _viewModel.SelectedTeacherIds.Add(_viewModel.Teachers[index].Id);
        UpdateSelectedLists();
    }

    private void OnRemoveTeacher(object sender, EventArgs e)
    {
        int index = TeacherPicker.SelectedIndex;
        if (index < 0 || index >= _viewModel.Teachers.Count) return;
        int id = _viewModel.Teachers[index].Id;
        if (id == _viewModel.LockedTeacherId) return;
        _viewModel.SelectedTeacherIds.Remove(id);
        UpdateSelectedLists();
    }

    private void OnAddClassroom(object sender, EventArgs e)
    {
        int index = ClassroomPicker.SelectedIndex;
        if (index < 0 || index >= _viewModel.Classrooms.Count) return;
        _viewModel.SelectedClassroomIds.Add(_viewModel.Classrooms[index].Id);
        UpdateSelectedLists();
    }

    private void OnRemoveClassroom(object sender, EventArgs e)
    {
        int index = ClassroomPicker.SelectedIndex;
        if (index < 0 || index >= _viewModel.Classrooms.Count) return;
        _viewModel.SelectedClassroomIds.Remove(_viewModel.Classrooms[index].Id);
        UpdateSelectedLists();
    }

    private async void OnSave(object sender, EventArgs e)
    {
        if (!_initialized || !SaveButton.IsEnabled) return;
        SaveButton.IsEnabled = false;
        try
        {
            _viewModel.SelectedSubjectIndex = SubjectPicker.SelectedIndex;
            _viewModel.Working.Note = NoteEditor.Text;
            _viewModel.SelectedLessonTypeIndex = LessonTypePicker.SelectedIndex;
            _viewModel.SelectedWeekDayIndex = WeekDayPicker.SelectedIndex;
            _viewModel.SelectedTimeslotIndex = TimeslotPicker.SelectedIndex;
            _viewModel.SelectedWeekNumberIndex = WeekNumberPicker.SelectedIndex;
            _viewModel.SelectedUnitIndex = UnitPicker.SelectedIndex;

            await _viewModel.SaveAsync();
            await Navigation.PopModalAsync();
            Saved?.Invoke(this, EventArgs.Empty);
        }
        catch (Exception ex)
        {
            await DisplayAlert("Error", ex.Message, "OK");
        }
        finally
        {
            SaveButton.IsEnabled = true;
        }
    }

    private async void OnCancel(object sender, EventArgs e)
        => await Navigation.PopModalAsync();
}
