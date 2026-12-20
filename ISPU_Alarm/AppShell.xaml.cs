using ISPU_Alarm.AppCore.Interfaces.Services;
using ISPU_Alarm.PL.Helpers;
using ISPU_Alarm.PL.ViewModels;
using ISPU_Alarm.PL.Views;
using ISPU_Alarm.PL.Interfaces;

namespace ISPU_Alarm;

public partial class AppShell : ContentPage
{
    private static readonly string[] Titles = ["О программе", "Анкета", "Загрузка", "Расписание",
        "Редактор", "Игры", "Отчёты", "Настройки"];
    private static readonly string[] Icons = ["nav_info.png", "nav_profile.png", "nav_download.png", "nav_schedule.png",
        "nav_edit.png", "nav_games.png", "nav_reports.png", "nav_settings.png"];
    private readonly QuestionnairePage _questionnaire;
    private readonly DownloadPage _download;
    private readonly DownloadViewModel _downloadModel;
    private readonly QuestionnaireViewModel _profile;
    private readonly SchedulePage _schedule;
    private readonly Label _placeholder;
    private TaskCompletionSource<bool>? _dialogCompletion;
    private bool _initialized;
    private bool _initializing;
    private bool _saved;

    public AppShell(QuestionnaireViewModel questionnaire, IScheduleDownloadService downloads,
        IDownloadEnvironment environment)
    {
        InitializeComponent();
        _questionnaire = new QuestionnairePage(questionnaire, this);
        _schedule = new SchedulePage { IsVisible = false };
        _profile = questionnaire;
        _downloadModel = new DownloadViewModel(downloads, environment,
            (title, message) => ShowDialogAsync(title, message, "Да", "Нет"), RefreshDownloadReferencesAsync);
        _downloadModel.DownloadsChanged += (_, _) => _schedule.SetDownloads(_downloadModel.Downloads.ToList());
        _download = new DownloadPage(_downloadModel) { IsVisible = false };
        _questionnaire.Saved += (_, _) =>
        {
            _saved = true;
            ApplyDownloadProfile();
        };
        PageHost.Children.Add(_download);
        PageHost.Children.Add(_schedule);
        _placeholder = DrawableElement.Text("Заполните, пожалуйста, анкету", 20);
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
            var icon = DrawableElement.Icon(Icons[i], Titles[i], 44, 7);
            icon.HorizontalOptions = LayoutOptions.Fill;
            icon.VerticalOptions = LayoutOptions.Fill;
            icon.WidthRequest = -1;
            icon.HeightRequest = -1;
            icon.Clicked += async (_, _) =>
            {
                if (_initializing || _downloadModel.Busy || _questionnaire.Busy || DialogOverlay.IsVisible) return;
                if (!_initialized) await InitializeAsync();
                if (_initialized && !DialogOverlay.IsVisible && !_questionnaire.Busy) Navigate(index);
            };
            DrawableElement.Add(TabBar, icon, 0, i);
        }
        Loaded += OnLoaded;
    }

    private async Task RefreshDownloadReferencesAsync()
    {
        await _profile.RefreshReferencesAsync();
        _downloadModel.UpdateReferences(_profile.Teachers.Select(t => t.Name ?? ""),
            _profile.Units.Select(u => u.Display));
    }

    private void ApplyDownloadProfile()
        => _downloadModel.ApplyProfile(!_profile.IsStudent, _profile.TargetText,
            _profile.Teachers.Select(t => t.Name ?? ""), _profile.Units.Select(u => u.Display));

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
            if (_saved) ApplyDownloadProfile();
            try { await _downloadModel.LoadLocalAsync(); }
            catch (Exception ex)
            {
                _schedule.ShowError($"Не удалось прочитать локальные расписания. {ex.Message}");
            }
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
        if (index != 2 && _download.IsVisible) _download.EndEditing();
        _download.IsVisible = index == 2 && _saved;
        _schedule.IsVisible = index == 3 && _saved;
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
        if (_download.IsVisible && _downloadModel.Busy)
        {
            _downloadModel.Cancel();
            return true;
        }
        return base.OnBackButtonPressed();
    }
}
