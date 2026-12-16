namespace ISPU_Alarm.PL.Helpers;

internal sealed class QuestionnaireEntry : Entry
{
    protected override void OnHandlerChanged()
    {
        base.OnHandlerChanged();
#if ANDROID
        if (Handler?.PlatformView is Android.Widget.EditText edit)
        {
            edit.BackgroundTintList = Android.Content.Res.ColorStateList.ValueOf(Android.Graphics.Color.Transparent);
            edit.SetPadding(edit.PaddingLeft, 0, edit.PaddingRight, 0);
        }
#elif WINDOWS
        if (Handler?.PlatformView is Microsoft.UI.Xaml.Controls.TextBox edit)
        {
            edit.BorderThickness = new Microsoft.UI.Xaml.Thickness(0, 0, 0, 1.5);
            edit.ClearValue(Microsoft.UI.Xaml.Controls.Control.BorderBrushProperty);
            edit.Background = new Microsoft.UI.Xaml.Media.SolidColorBrush(Microsoft.UI.Colors.Transparent);
            edit.Padding = new Microsoft.UI.Xaml.Thickness(0);
            edit.CornerRadius = new Microsoft.UI.Xaml.CornerRadius(0);
        }
#endif
    }
}
