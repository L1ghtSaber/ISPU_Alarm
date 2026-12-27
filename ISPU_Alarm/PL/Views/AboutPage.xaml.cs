using ISPU_Alarm.PL.Helpers;
using ISPU_Alarm.Resources.Strings;
using static ISPU_Alarm.PL.Controls.EditorFields;
using static ISPU_Alarm.PL.Helpers.DrawableElement;

namespace ISPU_Alarm.PL.Views;

public partial class AboutPage : ContentView
{
    private readonly List<Action> _collapse = [];
    private bool _loading;

    public AboutPage()
    {
        InitializeComponent();
#if WINDOWS
        string platform = About.PlatformWindows;
#elif ANDROID
        string platform = About.PlatformAndroid;
#elif IOS
        string platform = About.PlatformIOS;
#elif MACCATALYST
        string platform = About.PlatformMacOS;
#else
        string platform = DeviceInfo.Current.Platform.ToString();
#endif
        VersionLabel.Text = string.Format(About.VersionFormat, AppInfo.Current.VersionString, platform);
        DeveloperLabel.Text = string.Format(About.DeveloperFormat, About.Developer);
        ContactLabel.Text = string.Format(About.ContactFormat, About.Email);
        CollapseAction.Content = ActionButton(About.CollapseAll, "action_rollup.png", About.CollapseAll, CollapseAll);
        SizeChanged += (_, _) =>
        {
            if (Width > 0) Body.WidthRequest = Math.Min(Width, 960);
        };
        GuideHeader.SizeChanged += (_, _) =>
        {
            bool narrow = GuideHeader.Width < 320;
            Grid.SetRow(CollapseAction, narrow ? 1 : 0);
            Grid.SetColumn(CollapseAction, narrow ? 0 : 1);
            Grid.SetColumnSpan(CollapseAction, narrow ? 2 : 1);
            Grid.SetColumnSpan(GuideTitle, narrow ? 2 : 1);
        };
    }

    internal async Task ShowAsync()
    {
        if (_loading || Sections.Children.Count > 0) return;
        _loading = true;
        GuideError.IsVisible = false;
        try
        {
            var guide = await Task.Run(ReadGuideAsync);
            foreach (var section in guide)
                AddSection(section, open: _collapse.Count == 0);
            CollapseAction.IsVisible = true;
        }
        catch (Exception ex)
        {
            System.Diagnostics.Debug.WriteLine(ex);
            Sections.Children.Clear();
            _collapse.Clear();
            GuideError.IsVisible = true;
        }
        finally
        {
            _loading = false;
        }
    }

    private static async Task<IReadOnlyList<AboutMarkdownParser.Section>> ReadGuideAsync()
    {
        using var stream = await FileSystem.Current.OpenAppPackageFileAsync("About/About.ru.md");
        using var reader = new StreamReader(stream);
        return AboutMarkdownParser.Parse(await reader.ReadToEndAsync());
    }

    private void AddSection(AboutMarkdownParser.Section section, bool open)
    {
        var header = new ContentView();
        var body = new ContentView();
        void SetOpen(bool expanded)
        {
            if (header.Content != null && open == expanded) return;
            open = expanded;
            header.Content = Section(section.Title, null, open, () => SetOpen(!open), size: GuideTitle.FontSize);
            if (open && body.Content == null) body.Content = CreateField(section);
            body.IsVisible = open;
        }
        SetOpen(open);
        _collapse.Add(() => SetOpen(false));
        Sections.Children.Add(header);
        Sections.Children.Add(body);
    }

    private static Border CreateField(AboutMarkdownParser.Section section)
    {
        var panel = new VerticalStackLayout { Spacing = 6, Padding = 10 };
        foreach (var block in section.Blocks)
        {
            var label = Text(block.Text, 16);
            if (block.IsHeading) label.FontAttributes = FontAttributes.Bold;
            panel.Children.Add(label);
        }
        return Field(panel);
    }

    private void CollapseAll()
    {
        foreach (var collapse in _collapse) collapse();
    }
}
