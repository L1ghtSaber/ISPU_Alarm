using ISPU_Alarm.PL.ViewModels;

namespace ISPU_Alarm.PL.Views;

internal sealed class EditorPage : ContentView
{
    public EditorRequest? Request => BindingContext as EditorRequest;
    public void Open(EditorRequest? request) => BindingContext = request;
}
