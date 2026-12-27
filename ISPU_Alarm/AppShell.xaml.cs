using ISPU_Alarm.AppCore.Enums;
using ISPU_Alarm.Resources.Strings;
using ISPU_Alarm.AppCore.Interfaces.Services;
using ISPU_Alarm.PL.Helpers;
using ISPU_Alarm.PL.ViewModels;
using ISPU_Alarm.PL.Views;
using ISPU_Alarm.PL.Interfaces;

namespace ISPU_Alarm;

public partial class AppShell : ContentPage
{
    private static readonly string[] Titles = [Common.AboutTitle, Common.ProfileTitle, Common.DownloadTitle, Common.ScheduleTitle,
        Common.EditorTitle,
        Common.GamesTitle,
        Common.ReportsTitle,
        Common.SettingsTitle
    ];
    private static readonly string[] Icons = ["nav_info.png", "nav_profile.png", "nav_download.png", "nav_schedule.png",
        "nav_edit.png",
        "nav_games.png",
        "nav_reports.png",
        "nav_settings.png"
    ];
    private readonly AboutPage _about;
    private readonly QuestionnairePage _questionnaire;
    private readonly DownloadPage _download;
    private readonly DownloadViewModel _downloadModel;
    private readonly QuestionnaireViewModel _profile;
    private readonly SchedulePage _schedule;
    private readonly ScheduleViewModel _calendar;
    private readonly EditorPage _editor;
    private readonly ReportsPage _reports;
    private bool _dirty = true;
    private bool _landscape = false;
    private readonly Label _placeholder;
    private TaskCompletionSource<bool>? _dialogCompletion;
    private bool _initialized;
    private bool _initializing;
    private bool _saved;

    public AppShell(QuestionnaireViewModel questionnaire, IScheduleDownloadService downloads,
        IDownloadEnvironment environment, ScheduleViewModel calendar, IEditorService editor, IReportsService reports)
    {
        InitializeComponent();
        _about = new AboutPage { IsVisible = false };
        PageHost.Children.Add(_about);
        _questionnaire = new QuestionnairePage(questionnaire, this);
        _calendar = calendar;
        _schedule = new SchedulePage(calendar, OpenEditor) { IsVisible = false };
        _editor = new EditorPage(this, calendar, editor) { IsVisible = false };
        _editor.Saved += RefreshEditorDataAsync;
        _editor.ActionChanged += index =>
        {
            ActionTitle.Text = EditorViewModel.Titles[index];
            ActionLines.SelectedIndex = index;
        };
        for (int i = 0; i < EditorViewModel.Titles.Length; i++)
        {
            int index = i;
            var icon = DrawableElement.Icon(EditorViewModel.Icons[i], EditorViewModel.Titles[i], 44, 7);
            icon.HorizontalOptions = icon.VerticalOptions = LayoutOptions.Fill;
            icon.WidthRequest = icon.HeightRequest = -1;
            icon.Clicked += (_, _) => _editor.SelectAction(index);
            DrawableElement.Add(ActionTabs, icon, 0, i);
        }
        PageHost.Children.Add(_editor);
        _reports = new ReportsPage(reports) { IsVisible = false };
        PageHost.Children.Add(_reports);
        _profile = questionnaire;
        _downloadModel = new DownloadViewModel(downloads, environment,
            (title, message) => ShowDialogAsync(title, message, Common.Yes, Common.No), RefreshDownloadReferencesAsync);
        _downloadModel.DownloadsChanged += (_, _) =>
        {
            _calendar.DownloadsChanged(_downloadModel.EffectiveId, _downloadModel.Downloads);
            _dirty = true;
        };
        _download = new DownloadPage(_downloadModel) { IsVisible = false };
        _questionnaire.Saved += (_, _) =>
        {
            _saved = true;
            ApplyDownloadProfile();
        };
        PageHost.Children.Add(_download);
        PageHost.Children.Add(_schedule);
        _placeholder = DrawableElement.Text(UiMessages.CompleteProfile, 20);
        _placeholder.HorizontalTextAlignment = TextAlignment.Center;
        _placeholder.VerticalOptions = LayoutOptions.Center;
        _placeholder.Margin = new Thickness(16);
        _questionnaire.IsVisible = false;
        _placeholder.IsVisible = false;
        PageHost.Children.Add(_questionnaire);
        PageHost.Children.Add(_placeholder);
        _calendar.PropertyChanged += (_, _) =>
        {
            if (_schedule.IsVisible && !_calendar.Busy)
                UpdateScheduleVisibility();
        };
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
                if (_initialized && !DialogOverlay.IsVisible && !_questionnaire.Busy) await NavigateAsync(index);
            };
            DrawableElement.Add(TabBar, icon, 0, i);
        }
        Loaded += OnLoaded;
    }

    private async Task RefreshEditorDataAsync(EditorEntity entity)
    {
        _dirty = true;
        if (entity is not (EditorEntity.LESSON or EditorEntity.DOWNLOAD
            or EditorEntity.GROUP or EditorEntity.TEACHER
            or EditorEntity.SUBJECT or EditorEntity.ROOM)) return;
        await RefreshDownloadReferencesAsync();
        await _downloadModel.LoadLocalAsync();
    }

    private async Task RefreshDownloadReferencesAsync()
    {
        await _profile.RefreshReferencesAsync();
        _downloadModel.UpdateReferences(_profile.Teachers.Select(t => t.Name ?? ""),
            _profile.Units.Select(u => u.Display));
    }

    private void ApplyDownloadProfile()
    {
        _calendar.Profile(!_profile.IsStudent, _profile.TargetText);
        _reports.ApplyProfile(_profile.IsStudent, _profile.TargetText);
        _dirty = true;
        _downloadModel.ApplyProfile(!_profile.IsStudent, _profile.TargetText,
            _profile.Teachers.Select(t => t.Name ?? ""), _profile.Units.Select(u => u.Display));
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
            if (_saved) ApplyDownloadProfile();
            try { await _downloadModel.LoadLocalAsync(); }
            catch (Exception ex)
            {
                error = string.Format(UiMessages.LocalSchedulesReadFailed, ErrorMessages.Describe(ex));
            }
            _initialized = true;
            await NavigateAsync(_saved ? 3 : 1);
        }
        catch (Exception ex)
        {
            error = ErrorMessages.Describe(ex);
            await NavigateAsync(1);
        }
        finally
        {
            _initializing = false;
            MainLayout.IsVisible = true;
        }

        if (error is not null)
            await ShowDialogAsync(Common.Error, error, Common.Ok);
        else if (!_saved)
            await ShowDialogAsync("", UiMessages.Welcome, Common.Ok);
    }

    private static bool CanRotate
    {
        get
        {
#if ANDROID
            return DeviceInfo.Current.Idiom == DeviceIdiom.Phone;
#elif IOS
            return DeviceInfo.Current.Idiom == DeviceIdiom.Phone && OperatingSystem.IsIOSVersionAtLeast(16);
#else
            return false;
#endif
        }
    }

    private async void OnRefresh(object? sender, EventArgs e)
    {
        if (_schedule.IsVisible) await _schedule.RefreshAsync();
    }

    private void OnZoomIn(object? sender, EventArgs e) => _schedule.Zoom(true);
    private void OnZoomOut(object? sender, EventArgs e) => _schedule.Zoom(false);
    private void OnRotate(object? sender, EventArgs e) => Rotate();

    private void Rotate()
    {
        if (!CanRotate || !_schedule.IsVisible) return;
        SetOrientation(!_landscape);
    }

    private void SetOrientation(bool landscape)
    {
        if (!CanRotate) return;
#if ANDROID
        if (Platform.CurrentActivity is not { } activity) return;
        activity.RequestedOrientation = landscape ? Android.Content.PM.ScreenOrientation.Landscape
            : Android.Content.PM.ScreenOrientation.Portrait;
#elif IOS
        if (!OperatingSystem.IsIOSVersionAtLeast(16) ||
            Window?.Handler?.PlatformView is not UIKit.UIWindow { WindowScene: { } scene }) return;
        var mask = landscape ? UIKit.UIInterfaceOrientationMask.Landscape : UIKit.UIInterfaceOrientationMask.Portrait;
        scene.Windows.FirstOrDefault(w => w.IsKeyWindow)?.RootViewController?.SetNeedsUpdateOfSupportedInterfaceOrientations();
        scene.RequestGeometryUpdate(new UIKit.UIWindowSceneGeometryPreferencesIOS(mask), error =>
            Dispatcher.Dispatch(() =>
            {
                if (_landscape == landscape) ApplyOrientation(false);
                System.Diagnostics.Debug.WriteLine(error);
            }));
#endif
        ApplyOrientation(landscape);
    }

    private void ApplyOrientation(bool landscape)
    {
        _landscape = landscape;
        PageTitle.IsVisible = HeaderLines.IsVisible = BottomBar.IsVisible = !landscape;
        WideZoom.IsVisible = landscape;
        _schedule.SetLandscape(landscape);
    }

    private void OpenEditor(EditorRequest request)
    {
        if (!_saved || !_schedule.IsVisible || DialogOverlay.IsVisible) return;
        SwitchPage(4, request);
    }

    private async Task NavigateAsync(int index)
    {
        bool openingReports = index == 6 && _saved && !_reports.IsVisible;
        SwitchPage(index);
        if (index == 0) await _about.ShowAsync();
        else if (openingReports) await _reports.ShowAsync();
        else if (_schedule.IsVisible)
        {
            bool reset = _dirty;
            _dirty = false;
            await _schedule.ShowAsync(reset);
        }
    }

    private void SwitchPage(int index, EditorRequest? request = null)
    {
        if (_landscape || (index == 3 && _saved && !_schedule.IsVisible))
            SetOrientation(false);
        if (_schedule.IsVisible && index != 3)
            _schedule.Leave();
        if (_editor.IsVisible && index != 4) _editor.Leave();
        if (_reports.IsVisible && index != 6) _reports.Leave();
        _reports.IsVisible = index == 6 && _saved;
        _editor.IsVisible = index == 4 && _saved;
        ActionBar.IsVisible = ActionTitle.IsVisible = _editor.IsVisible;
        // вертикали верхнего ряда заканчиваются на оси общей горизонтали
        CommonBar.Margin = new Thickness(0, _editor.IsVisible ? 58 : 0, 0, 0);
        if (_editor.IsVisible) _editor.Open(request);
        if (index != 1 && _questionnaire.IsVisible)
            _questionnaire.EndEditing();
        if (index != 2 && _download.IsVisible)
            _download.EndEditing();
        _download.IsVisible = index == 2 && _saved;
        _schedule.IsVisible = index == 3 && _saved;

        PageTitle.Text = Titles[index];
        FooterLines.SelectedIndex = index;

        _about.IsVisible = index == 0;
        _questionnaire.IsVisible = index == 1;

        bool comingSoon = index == 7 || (index == 5 && _saved);

        _placeholder.Text = comingSoon
            ? UiMessages.ComingSoon
            : UiMessages.CompleteProfile;

        _placeholder.IsVisible = comingSoon || (!_saved && index is not (0 or 1));

        UpdateScheduleVisibility();
    }

    private void UpdateScheduleVisibility()
    {
        bool empty = _schedule.IsVisible && _calendar.IsEmpty;
        bool showControls = _schedule.IsVisible && !empty &&
                            (_calendar.Calendar.Rows.Count > 0 || _calendar.Message.Length > 0);

        if (empty && _landscape)
            SetOrientation(false);

        RotateButton.IsVisible = showControls && CanRotate;
        RefreshButton.IsVisible = showControls;
        WideZoom.IsVisible = showControls && _landscape;

        PageTitle.Margin = new Thickness(showControls ? 46 : 8, 0);

        if (_schedule.IsVisible)
        {
            _placeholder.Text = UiMessages.DownloadSchedulePrompt;
            _placeholder.IsVisible = empty;
        }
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

    internal bool DialogVisible => DialogOverlay.IsVisible;
    private CancellationTokenSource? _progress;

    internal async Task RunWithProgressAsync(string title, Func<CancellationToken, Action<string>, Task> run)
    {
        using var cancel = new CancellationTokenSource();
        _ = ShowDialogAsync(title, UiMessages.Preparing, Common.Stop);
        _progress = cancel;
        try
        {
            await run(cancel.Token, message =>
            {
                if (!cancel.IsCancellationRequested) DialogMessage.Text = message;
            });
            cancel.Token.ThrowIfCancellationRequested();
        }
        finally
        {
            _progress = null;
            DialogAccept.IsEnabled = true;
            CloseDialog(false);
        }
    }

    private void OnDialogAccept(object? sender, EventArgs e) => CloseDialog(true);
    private void OnDialogCancel(object? sender, EventArgs e) => CloseDialog(false);

    private void CloseDialog(bool accepted)
    {
        if (_progress != null)
        {
            DialogAccept.IsEnabled = false;
            DialogMessage.Text = UiMessages.Stopping;
            _progress.Cancel();
            return;
        }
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
        if (_schedule.IsVisible && _schedule.CloseChoices()) return true;
        if (_reports.IsVisible && _reports.Cancel()) return true;
        if (_landscape) { Rotate(); return true; }
        if (_editor.IsVisible && _editor.ListVisible)
        {
            _editor.CloseList();
            return true;
        }
        if (_editor.IsVisible && _editor.Request != null)
        {
            SwitchPage(3);
            _schedule.Resume();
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
