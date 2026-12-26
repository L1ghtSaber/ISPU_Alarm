using ISPU_Alarm.PL.ViewModels;
using BoardImage = Microsoft.Maui.Graphics.IImage;

namespace ISPU_Alarm.PL.Controls;

internal sealed partial class ScheduleBoard
{
    private readonly Dictionary<EditorMode, (BoardImage Image, float Width, float Height)> _icons = [];
    private int _generation;

    private async void LoadIcons(object? sender, EventArgs e)
    {
        int generation = ++_generation;
        foreach (var (mode, name) in new[]
        {
            (Create: EditorMode.CREATE, "action_add"),
            (Update: EditorMode.UPDATE, "nav_edit"),
            (Delete: EditorMode.DELETE, "action_delete")
        })
        {
            if (_icons.ContainsKey(mode)) continue;
            try
            {
                var image = await ReadIconAsync(name);
                if (generation != _generation)
                {
                    image?.Dispose();
                    return;
                }
                if (image is { Width: > 0, Height: > 0 })
                {
                    float w = image.Width, h = image.Height;
                    float scale = IconSize / Math.Max(w, h);
                    _icons[mode] = (image, w * scale, h * scale);
                }
                else image?.Dispose();
            }
            catch (Exception ex)
            {
                System.Diagnostics.Debug.WriteLine($"Не удалось прочитать значок {name}: {ex.Message}");
            }
            if (generation != _generation) return;
        }
        Invalidate();
    }

    private void ReleaseIcons(object? sender, EventArgs e)
    {
        ++_generation;
        foreach (var icon in _icons.Values) icon.Image.Dispose();
        ResetLabels();
        _icons.Clear();
    }

    // MauiImage преобразует SVG в платформенные изображения на этапе сборки
    private static Task<BoardImage?> ReadIconAsync(string name)
    {
#if ANDROID
        var context = Android.App.Application.Context;
        var resources = context.Resources!;
        int id = resources.GetIdentifier(name, "drawable", context.PackageName);
        if (id == 0) id = resources.GetIdentifier(name, "mipmap", context.PackageName);
        if (id == 0) return Task.FromResult<BoardImage?>(null);
        using var stream = resources.OpenRawResource(id);
        return Task.FromResult<BoardImage?>(Microsoft.Maui.Graphics.Platform.PlatformImage.FromStream(stream));
#elif WINDOWS
        return ReadWindowsAsync(name);
#elif IOS || MACCATALYST
        using var native = UIKit.UIImage.FromBundle(name + ".png");
        using var data = native?.AsPNG();
        using var stream = data?.AsStream();
        return Task.FromResult<BoardImage?>(stream == null ? null :
            Microsoft.Maui.Graphics.Platform.PlatformImage.FromStream(stream));
#else
        return Task.FromResult<BoardImage?>(null);
#endif
    }

#if WINDOWS
    private static async Task<BoardImage?> ReadWindowsAsync(string name)
    {
        using var stream = new MemoryStream();
        var path = Directory.EnumerateFiles(AppContext.BaseDirectory, name + ".scale-*.png")
            .OrderByDescending(file => file).FirstOrDefault() ?? Path.Combine(AppContext.BaseDirectory, name + ".png");
        if (File.Exists(path))
        {
            await using var file = File.OpenRead(path);
            await file.CopyToAsync(stream);
        }
        else
        {
            var file = await Windows.Storage.StorageFile.GetFileFromApplicationUriAsync(new Uri($"ms-appx:///{name}.png"));
            await using var source = await file.OpenStreamForReadAsync();
            await source.CopyToAsync(stream);
        }
        stream.Position = 0;
        return new Microsoft.Maui.Graphics.Platform.PlatformImageLoadingService().FromStream(stream, ImageFormat.Png);
    }
#endif
}
