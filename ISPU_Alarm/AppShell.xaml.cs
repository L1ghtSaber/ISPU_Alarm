using ISPU_Alarm.PL.Helpers;
using ISPU_Alarm.PL.ViewModels;
using ISPU_Alarm.PL.Views;

namespace ISPU_Alarm;

public partial class AppShell : ContentPage
{
    private static readonly string[] Titles = ["О программе", "Анкета", "Загрузка", "Расписание",
        "Редактор", "Игры", "Отчёты", "Настройки"];
    private static readonly string[] Icons = ["nav_info.png", "nav_profile.png", "nav_download.png", "nav_schedule.png",
        "nav_edit.png", "nav_games.png", "nav_reports.png", "nav_settings.png"];
    private readonly QuestionnairePage _questionnaire;
    private readonly Label _placeholder;
    private TaskCompletionSource<bool>? _dialogCompletion;
    private bool _initialized;
    private bool _initializing;
    private bool _saved;

    public AppShell(QuestionnaireViewModel questionnaire)
    {
        InitializeComponent();
        _questionnaire = new QuestionnairePage(questionnaire, this);
        _questionnaire.Saved += (_, _) => _saved = true;
        _placeholder = UiElements.Text("Заполните, пожалуйста, анкету", 20);
        _placeholder.HorizontalTextAlignment = TextAlignment.Center;
        _placeholder.VerticalOptions = LayoutOptions.Center;
        _placeholder.Margin = new Thickness(16);
        _questionnaire.IsVisible = false;
        _placeholder.IsVisible = false;
        PageHost.Children.Add(_questionnaire);
        PageHost.Children.Add(_placeholder);
        for (int i = 0; i < Titles.Length; i++)
        {
            int index = i;
            TabBar.ColumnDefinitions.Add(new ColumnDefinition(GridLength.Star));
            var icon = UiElements.Icon(Icons[i], Titles[i], 44, 7);
            icon.HorizontalOptions = LayoutOptions.Fill;
            icon.VerticalOptions = LayoutOptions.Fill;
            icon.WidthRequest = -1;
            icon.HeightRequest = -1;
            icon.Clicked += async (_, _) =>
            {
                if (_initializing || _questionnaire.Busy || DialogOverlay.IsVisible) return;
                if (!_initialized) await InitializeAsync();
                if (_initialized && !DialogOverlay.IsVisible && !_questionnaire.Busy) Navigate(index);
            };
            UiElements.Add(TabBar, icon, 0, i);
        }
        Loaded += OnLoaded;
    }

    private async void OnLoaded(object? sender, EventArgs e)
    {
        await InitializeAsync();
    }

    private async Task InitializeAsync()
    {
        if (_initialized || _initializing || _questionnaire.Busy) return;
        _initializing = true;
        string? error = null;
        try
        {
            await _questionnaire.InitializeAsync();
            _saved = _questionnaire.IsSaved;
            _initialized = true;
            Navigate(_saved ? 3 : 1);
        }
        catch (Exception ex)
        {
            error = ex.Message;
            Navigate(1);
        }
        finally
        {
            _initializing = false;
            MainLayout.IsVisible = true;
        }

        if (error is not null)
            await ShowDialogAsync("Ошибка", error, "ОК");
        else if (!_saved)
            await ShowDialogAsync("", "Приветствуем! Заполните, пожалуйста, анкету о себе, для дальнейшей корректной работы приложения", "ОК");
    }

    private void Navigate(int index)
    {
        if (index != 1 && _questionnaire.IsVisible) _questionnaire.EndEditing();
        PageTitle.Text = Titles[index];
        FooterLines.SelectedIndex = index;
        _questionnaire.IsVisible = index == 1;
        _placeholder.IsVisible = index != 1 && !_saved && index is not (0 or 7);
    }

    internal Task<bool> ShowDialogAsync(string title, string message, string accept, string? cancel = null)
    {
        if (_dialogCompletion is not null)
            throw new InvalidOperationException("Диалог уже открыт.");
        _dialogCompletion = new TaskCompletionSource<bool>(TaskCreationOptions.RunContinuationsAsynchronously);
        DialogTitle.Text = title;
        DialogTitle.IsVisible = !string.IsNullOrWhiteSpace(title);
        DialogMessage.Text = message;
        DialogAccept.Text = accept;
        DialogCancel.Text = cancel ?? "";
        DialogCancel.IsVisible = cancel is not null;
        Grid.SetColumn(DialogAccept, cancel is null ? 0 : 1);
        Grid.SetColumnSpan(DialogAccept, cancel is null ? 2 : 1);
        MainLayout.IsEnabled = false;
        DialogOverlay.IsVisible = true;
        return _dialogCompletion.Task;
    }

    private void OnDialogAccept(object? sender, EventArgs e) => CloseDialog(true);
    private void OnDialogCancel(object? sender, EventArgs e) => CloseDialog(false);

    private void CloseDialog(bool accepted)
    {
        var completion = _dialogCompletion;
        if (completion is null) return;
        _dialogCompletion = null;
        DialogOverlay.IsVisible = false;
        MainLayout.IsEnabled = true;
        completion.TrySetResult(accepted);
    }

    protected override bool OnBackButtonPressed()
    {
        if (DialogOverlay.IsVisible)
        {
            CloseDialog(!DialogCancel.IsVisible);
            return true;
        }
        return base.OnBackButtonPressed();
    }
}
