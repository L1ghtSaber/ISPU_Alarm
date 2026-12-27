using ISPU_Alarm.Resources.Strings;
using ISPU_Alarm.AppCore.Enums;
using ISPU_Alarm.PL.Helpers;
using ISPU_Alarm.PL.ViewModels;
using ISPU_Alarm.PL.Controls;

namespace ISPU_Alarm.PL.Views;

public partial class SchedulePage : ContentView
{
    private sealed record LayerField(Border Border, Entry Text, ImageButton Arrow);
    private readonly string _search = Common.SearchPlaceholder;
    private readonly string _choose = Schedule.ChooseSchedule;
    private readonly string _remove = Schedule.RemoveSchedule;
    private readonly List<LayerField> _fields = [];
    private readonly ScheduleViewModel _model;
    private readonly ScheduleBoard _board;
    private readonly IDispatcherTimer _clock;
    private bool _reset, _changing, _adding;
    private int _index = -1;

    internal SchedulePage(ScheduleViewModel model, Action<EditorRequest> edit)
    {
        InitializeComponent();
        BindingContext = _model = model;
        _board = new(model) { DismissChoices = CloseChoices };
        _board.Edit += edit;
        Table.Children.Add(_board);
        _clock = Dispatcher.CreateTimer();
        _clock.Interval = TimeSpan.FromSeconds(15);
        _clock.Tick += (_, _) => _board.Invalidate();
        Unloaded += (_, _) => _clock.Stop();
        Loaded += (_, _) => { if (IsVisible) _clock.Start(); };
        foreach (var kind in Enum.GetValues<NormLessonType>())
        {
            var text = DrawableElement.Text(_board.Abbreviation(kind), 11);
            text.FontAttributes = FontAttributes.Bold;
            text.TextColor = kind == NormLessonType.EXAM ? Colors.White : Colors.Black;
            text.HorizontalTextAlignment = TextAlignment.Center;
            Legend.Children.Add(new Border
            {
                Content = text, Padding = new Thickness(9, 2), StrokeThickness = 0,
                StrokeShape = new Microsoft.Maui.Controls.Shapes.RoundRectangle { CornerRadius = 5 },
                BackgroundColor = LessonTypeColorizer.ToColor(kind)
            });
        }
        SizeChanged += (_, _) =>
        {
            ResizeLayers();
            Dispatcher.Dispatch(PositionList);
        };
        LayerScroll.Scrolled += (_, _) => PositionList();
        ModeField.SizeChanged += (_, _) => PositionList();
        Viewport.IsVisible = false;

        model.PropertyChanged += (_, _) =>
        {
            Options.IsEnabled = !model.Busy;
            ShowNotice();

            if (model.Busy) return;

            Viewport.IsVisible = !model.IsEmpty;

            if (model.IsEmpty)
            {
                CloseChoices();
                return;
            }

            ModeValue.Text = model.PeriodName;
            BuildLayers();
            _board.Refresh(_reset);
            _reset = false;
        };
    }

    private void ShowNotice() => Notice.IsVisible = Options.IsVisible && !_model.Busy && _model.Message.Length != 0;

    internal void SetLandscape(bool landscape)
    {
        CloseChoices();
        Options.IsVisible = !landscape;
        //Spinner.Opacity = landscape ? 0 : 1;
        ShowNotice();
    }

    internal Task RefreshAsync() => _model.Busy ? Task.CompletedTask : LoadAsync(true);

    internal void Zoom(bool larger)
    {
        CloseChoices();
        _board.Zoom(larger ? 1.15f : 1 / 1.15f);
    }

    internal async Task ShowAsync(bool reset)
    {
        _board.ResetLabels();
        _clock.Start();
        if (reset || _model.Calendar.Rows.Count == 0) await LoadAsync(true);
        else _board.Invalidate();
    }

    internal void Resume()
    {
        _clock.Start();
        _board.Invalidate();
    }

    internal void Leave()
    {
        _clock.Stop();
        _board.ResetLabels();
        CloseChoices();
    }

    private async Task LoadAsync(bool reset, int direction = 0, int? days = null)
    {
        if (_model.Busy && !reset) return;
        CloseChoices();
        _reset |= reset;
        await _model.LoadAsync(reset, direction, days);
    }

    private void BuildLayers()
    {
        _changing = true;
        _fields.Clear();
        LayerBar.Children.Clear();
        for (int i = 0; i < _model.Layers.Count; i++)
            AddField(i, _model.Layers[i].Caption);
        if (_adding) AddField(_model.Layers.Count, "");
        else if (_fields.Count < 3 && _model.Choices.Count > _fields.Count)
        {
            var add = DrawableElement.Icon("action_add.png", Schedule.AddSchedule, 44, 11);
            add.VerticalOptions = LayoutOptions.Start;
            add.Clicked += AddLayer;
            LayerBar.Children.Add(add);
        }
        ResizeLayers();
        _changing = false;
    }

    private void ResizeLayers()
    {
        if (_fields.Count == 0 || Width <= 0) return;
        double extra = LayerBar.Children.Count > _fields.Count ? 50 : 0;
        double width = Math.Clamp((Width - 16 - extra + 6) / _fields.Count - 30, 143, 298);
        foreach (var field in _fields) field.Border.WidthRequest = width;
    }

    private void AddField(int index, string value)
    {
        var entry = DrawableElement.Input(_search, 16);
        entry.Text = value;
        entry.IsSpellCheckEnabled = entry.IsTextPredictionEnabled = false;
        var arrow = DrawableElement.Icon("action_dropdown.png", _choose, 36, 8);
        var border = DrawableElement.Field(DrawableElement.TextFieldGrid(entry, arrow, 3), 3);
        _fields.Add(new(border, entry, arrow));
        var field = new Grid
        {
            ColumnDefinitions = { new ColumnDefinition(new GridLength(24)), new ColumnDefinition(GridLength.Auto) },
            RowDefinitions = { new RowDefinition(GridLength.Auto), new RowDefinition(GridLength.Auto) },
            VerticalOptions = LayoutOptions.Start
        };
        DrawableElement.Add(field, DrawableElement.Text($"{index + 1})", 16), 0, 0);
        DrawableElement.Add(field, border, 0, 1);
        if (_model.Layers.Count > 1 || index == _model.Layers.Count)
        {
            var remove = DrawableElement.Icon("action_delete.png", _remove, 34, 8);
            remove.HorizontalOptions = LayoutOptions.End;
            remove.Clicked += (_, _) =>
            {
                CloseChoices();
                if (index < _model.Layers.Count) _model.Select(index, null);
            };
            DrawableElement.Add(field, remove, 1, 1);
        }
        LayerBar.Children.Add(field);
        border.SizeChanged += (_, _) => PositionList();
        arrow.Clicked += (_, _) =>
        {
            if (Popup.IsVisible && _index == index) CloseChoices();
            else OpenLayer(index, null);
        };
        entry.Focused += (_, _) =>
        {
            if (_changing) return;
            OpenLayer(index, null);
            entry.CursorPosition = 0;
            entry.SelectionLength = entry.Text?.Length ?? 0;
        };
        entry.TextChanged += (_, e) =>
        {
            if (!_changing && entry.IsFocused) OpenLayer(index, e.NewTextValue);
        };
        entry.Completed += (_, _) =>
        {
            if (_index != index || !Popup.IsVisible) return;
            if (Results.ItemsSource is not List<ScheduleOption> { Count: > 0 } list)
            {
                CloseChoices();
                return;
            }
            var match = list.FirstOrDefault(o => o.Text == entry.Text) ?? list[0];
            // при одинаковых подписях оставляем выбор пользователю
            if (list.Any(o => o != match && o.Text == match.Text)) return;
            ApplyLayer(match);
        };
    }

    private async void AddLayer(object? sender, EventArgs e)
    {
        CloseChoices();
        _adding = true;
        BuildLayers();
        var last = _fields[^1];
        OpenLayer(_fields.Count - 1, null);
        try
        {
            await Task.Yield();
            if (!_adding || _fields.Count == 0 || _fields[^1] != last) return;
            await LayerScroll.ScrollToAsync(last.Border, ScrollToPosition.End, false);
            if (_adding && _fields[^1] == last) PositionList();
        }
        catch (Exception ex)
        {
            System.Diagnostics.Debug.WriteLine(ex);
        }
    }

    private void OpenLayer(int index, string? query)
    {
        if (_model.Busy || index >= _fields.Count) return;
        if (Popup.IsVisible && _index != index)
        {
            bool rebuilding = _adding;
            CloseChoices();
            if (rebuilding && index < _fields.Count)
            {
                var next = _fields[index].Text;
                Dispatcher.Dispatch(() => next.Focus());
            }
        }
        if (index >= _fields.Count) return;
        _index = index;
        _fields[index].Arrow.Rotation = 180;
        ShowList(_model.LayerOptions(index, query));
    }

    private void ToggleModes(object? sender, EventArgs e)
    {
        bool open = Popup.IsVisible && _index < 0;
        CloseChoices();
        if (open || _model.Busy) return;
        ModeArrow.Rotation = 180;
        ShowList(_model.PeriodOptions());
    }

    private void ShowList(List<ScheduleOption> options)
    {
        Results.SelectedItem = null;
        Results.ItemsSource = options;
        Popup.IsVisible = true;
        PositionList();
    }

    private void PositionList()
    {
        if (!Popup.IsVisible || _changing || Width <= 0 || Height <= 0 || _index >= _fields.Count) return;
        var anchor = _index < 0 ? ModeField : _fields[_index].Border;
        double x = 0, y = 0;
        for (Element? item = anchor; item != null && item != Viewport; item = item.Parent)
        {
            if (item is not View view) continue;
            x += view.X;
            y += view.Y;
            if (view is ScrollView scroll) x -= scroll.ScrollX;
        }
        int count = (Results.ItemsSource as List<ScheduleOption>)?.Count ?? 0;
        if (anchor.Width <= 0 || anchor.Height <= 0) return;
        double width = Math.Min(Width, anchor.Width);
        double requested = 6 + Math.Clamp(count, 1, 4) * 37;
        double below = Math.Max(0, Height - y - anchor.Height + 2);
        bool up = below < requested && y > below;
        double height = Math.Min(requested, up ? y + 2 : below);
        double top = up ? y - height + 2 : y + anchor.Height - 2;
        AbsoluteLayout.SetLayoutBounds(Popup, new Rect(Math.Clamp(x, 0, Width - width), top, width, height));
    }

    private async void Choose(object? sender, SelectionChangedEventArgs e)
    {
        if (!Popup.IsVisible || e.CurrentSelection.FirstOrDefault() is not ScheduleOption option) return;
        if (option.Days is int days)
        {
            CloseChoices();
            if (days != _model.Days) await LoadAsync(false, 0, days);
        }
        else ApplyLayer(option);
    }

    private void ApplyLayer(ScheduleOption option)
    {
        int index = _index;
        CloseChoices();
        if (option.Choice != null) _model.Select(index, option.Choice);
    }

    internal bool CloseChoices()
    {
        if (!Popup.IsVisible && !_adding) return false;
        _changing = true;
        Popup.IsVisible = false;
        ModeArrow.Rotation = 0;
        if (_index >= 0 && _index < _fields.Count)
        {
            var field = _fields[_index];
            field.Arrow.Rotation = 0;
            field.Text.Unfocus();
            if (_index < _model.Layers.Count) field.Text.Text = _model.Layers[_index].Caption;
        }
        _index = -1;
        _changing = false;
        if (_adding)
        {
            _adding = false;
            BuildLayers();
        }
        return true;
    }

    private void Smaller(object? sender, EventArgs e) => Zoom(false);
    private void Larger(object? sender, EventArgs e) => Zoom(true);
    private async void Previous(object? sender, EventArgs e) => await LoadAsync(false, -1);
    private async void Next(object? sender, EventArgs e) => await LoadAsync(false, 1);
}
