namespace ISPU_Alarm.PL.Helpers;

internal static class TimeSelection
{
    public static async Task<TimeSpan?> ShowAsync(Page page, View anchor, TimeSpan initial)
    {
#if WINDOWS
        if (anchor.Handler?.PlatformView is not Microsoft.UI.Xaml.FrameworkElement native || !native.IsLoaded)
            return null;
        // ширина кнопки часов недостаточна для двух колонок выбора времени
        for (Element? current = anchor.Parent; current != null; current = current.Parent)
        {
            if (current is not VisualElement visual ||
                visual.Handler?.PlatformView is not Microsoft.UI.Xaml.FrameworkElement candidate ||
                !candidate.IsLoaded || candidate.XamlRoot != native.XamlRoot)
                continue;
            if (candidate.ActualWidth > native.ActualWidth)
                native = candidate;
            if (native.ActualWidth >= 180)
                break;
        }
        var flyout = new Microsoft.UI.Xaml.Controls.TimePickerFlyout
        {
            ClockIdentifier = "24HourClock",
            MinuteIncrement = 1,
            Time = initial
        };
        try { return await flyout.ShowAtAsync(native); }
        catch (OperationCanceledException) { return null; }
#elif ANDROID
        if (anchor.Handler?.PlatformView is not Android.Views.View native || native.Context is null)
            return null;
        var completion = new TaskCompletionSource<TimeSpan?>(TaskCreationOptions.RunContinuationsAsynchronously);
        TimeSpan? selected = null;
        using var dialog = new Android.App.TimePickerDialog(native.Context,
            (_, e) => selected = new TimeSpan(e.HourOfDay, e.Minute, 0), initial.Hours, initial.Minutes, true);
        dialog.SetCanceledOnTouchOutside(true);
        dialog.DismissEvent += (_, _) => completion.TrySetResult(selected);
        dialog.Show();
        return await completion.Task;
#else
        // на остальных платформах используем видимый нативный TimePicker в модальной странице
        var completion = new TaskCompletionSource<TimeSpan?>(TaskCreationOptions.RunContinuationsAsynchronously);
        var picker = new TimePicker { Format = "HH:mm", Time = initial, HorizontalOptions = LayoutOptions.Center };
        var accept = new Button { Text = "ОК" };
        var cancel = new Button { Text = "Отмена" };
        var modal = new ContentPage
        {
            Content = new VerticalStackLayout
            {
                Padding = 20, Spacing = 12, VerticalOptions = LayoutOptions.Center,
                Children = { picker, accept, cancel }
            }
        };
        TimeSpan? selected = null;
        bool closing = false;
        async Task CloseAsync(bool confirmed)
        {
            if (closing) return;
            closing = true;
            selected = confirmed ? picker.Time : null;
            await page.Navigation.PopModalAsync();
        }
        accept.Clicked += async (_, _) => await CloseAsync(true);
        cancel.Clicked += async (_, _) => await CloseAsync(false);
        modal.Disappearing += (_, _) => completion.TrySetResult(selected);
        await page.Navigation.PushModalAsync(modal);
        return await completion.Task;
#endif
    }
}
