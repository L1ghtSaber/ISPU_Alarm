﻿using ISPU_Alarm.Models;
using ISPU_Alarm.Services;

namespace ISPU_Alarm;

public partial class LessonEditPage : ContentPage
{
    private readonly ScheduleService _service;
    private readonly Lesson? _original; // null при добавлении, занятие при редактировании

    // заблокированные поля (зависят от того, чьё расписание)
    private readonly int? _lockTeacherId;
    private readonly int? _lockUnitId;
    private readonly short? _lockWeekNumber;
    
    private Lesson _working = new();
    
    private List<Subject> _subjects = new();
    private List<Teacher> _teachers = new();
    private List<Classroom> _classrooms = new();
    private List<LessonType> _types = new();
    private List<WeekDay> _days = new();
    private List<Timeslot> _slots = new();
    private List<AcademicUnit> _units = new();

    public LessonEditPage(
        ScheduleService service,
        Lesson? lesson,
        int? lockTeacherId = null,
        int? lockUnitId = null,
        short? lockWeekNumber = null)
    {
        InitializeComponent();
        _service = service;
        _original = lesson;
        _lockTeacherId = lockTeacherId;
        _lockUnitId = lockUnitId;
        _lockWeekNumber = lockWeekNumber;

        Header.Text = lesson is null ? "Новое занятие" : $"Занятие #{lesson.Id}";
        Loaded += async (_, _) => await InitAsync();
    }

    private async Task InitAsync()
    {
        _subjects = await _service.GetSubjectsAsync();
        _teachers = await _service.GetTeachersAsync();
        _classrooms = await _service.GetClassroomsAsync();
        _types = await _service.GetLessonTypesAsync();
        _days = await _service.GetWeekDaysAsync();
        _slots = await _service.GetTimeslotsAsync();
        _units = await _service.GetAcademicUnitsAsync();
        
        SubjectPicker.ItemsSource = _subjects.Select(s => s.Name).ToList();
        TeacherPicker.ItemsSource = _teachers.Select(t => t.Name ?? "").ToList();
        ClassroomPicker.ItemsSource = _classrooms.Select(c => c.Name).ToList();
        LessonTypePicker.ItemsSource = _types.Select(t => KindTransform.ToRus(t.Name)).ToList();
        WeekDayPicker.ItemsSource = _days.Select(d => d.Name).ToList();
        TimeslotPicker.ItemsSource = _slots
            .Select(s => $"{s.StartTime:hh\\:mm}–{s.EndTime:hh\\:mm}").ToList();
        WeekNumberPicker.ItemsSource = new List<string> { "1", "2" };
        UnitPicker.ItemsSource = _units.Select(u => u.Display).ToList();
        
        if (_original is not null)
            FillFrom(_original);
        else
        {
            WeekNumberPicker.SelectedIndex = (_lockWeekNumber ?? 1) - 1;

            if (_lockTeacherId.HasValue)
                TeacherPicker.SelectedIndex =
                    _teachers.FindIndex(t => t.Id == _lockTeacherId.Value);

            if (_lockUnitId.HasValue)
                UnitPicker.SelectedIndex =
                    _units.FindIndex(u => u.Id == _lockUnitId.Value);
        }
        
        if (_lockTeacherId.HasValue)
        {
            TeacherPicker.IsEnabled = false;
        }

        if (_lockUnitId.HasValue)
        {
            UnitPicker.IsEnabled = false;
        }

        if (_lockWeekNumber.HasValue)
        {
            WeekNumberPicker.IsEnabled = false;
        }
    }

    private void FillFrom(Lesson l)
    {
        _working = l;
        
        if (l.SubjectId is int sid) SubjectPicker.SelectedIndex = _subjects.FindIndex(s => s.Id == sid);
        if (l.TeacherId is int tid) TeacherPicker.SelectedIndex = _teachers.FindIndex(t => t.Id == tid);
        if (l.ClassroomId is int cid) ClassroomPicker.SelectedIndex = _classrooms.FindIndex(c => c.Id == cid);
        if (l.LessonTypeId is short lt) LessonTypePicker.SelectedIndex = _types.FindIndex(t => t.Id == lt);
        if (l.WeekDayId is short wd) WeekDayPicker.SelectedIndex = _days.FindIndex(d => d.Id == wd);
        if (l.TimeslotId is short ts) TimeslotPicker.SelectedIndex = _slots.FindIndex(s => s.Id == ts);
        if (l.WeekNumber is short wn) WeekNumberPicker.SelectedIndex = wn - 1;
        if (l.AcademicUnitId is int au) UnitPicker.SelectedIndex = _units.FindIndex(u => u.Id == au);
    }

    private async void OnSave(object sender, EventArgs e)
    {
        try
        {
            _working.SubjectId = _subjects.ElementAtOrDefault(SubjectPicker.SelectedIndex)?.Id;
            _working.ClassroomId = _classrooms.ElementAtOrDefault(ClassroomPicker.SelectedIndex)?.Id;
            _working.LessonTypeId = _types.ElementAtOrDefault(LessonTypePicker.SelectedIndex)?.Id;
            _working.WeekDayId = _days.ElementAtOrDefault(WeekDayPicker.SelectedIndex)?.Id;
            _working.TimeslotId = _slots.ElementAtOrDefault(TimeslotPicker.SelectedIndex)?.Id;
            
            _working.TeacherId = _lockTeacherId ?? _teachers.ElementAtOrDefault(TeacherPicker.SelectedIndex)?.Id;
            _working.AcademicUnitId = _lockUnitId ?? _units.ElementAtOrDefault(UnitPicker.SelectedIndex)?.Id;
            _working.WeekNumber = _lockWeekNumber ?? (short?)(WeekNumberPicker.SelectedIndex + 1);
            
            if (_original is null)
                await _service.AddLessonAsync(_working);
            else
                await _service.UpdateLessonAsync(_working);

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