using Microsoft.Extensions.DependencyInjection;

namespace ISPU_Alarm;

public partial class App : Application
{
    private readonly IServiceProvider _services;

    public App(IServiceProvider services)
    {
        InitializeComponent();
        _services = services;
    }

    protected override Window CreateWindow(IActivationState? activationState)
    {
        var window = new Window(_services.GetRequiredService<AppShell>()) { Title = "ISPU Alarm" };
#if WINDOWS
        var titleBar = new TitleBar { Title = window.Title, Icon = "appiconLogo.png" };
        titleBar.SetDynamicResource(VisualElement.BackgroundColorProperty, "UiBackground");
        titleBar.SetDynamicResource(TitleBar.ForegroundColorProperty, "UiForeground");
        window.TitleBar = titleBar;
#endif
        return window;
    }
}
