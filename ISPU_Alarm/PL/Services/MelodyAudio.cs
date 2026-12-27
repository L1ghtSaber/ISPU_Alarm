using ISPU_Alarm.AppCore.Interfaces.Errors;
using ISPU_Alarm.Resources.Strings;
using Stream = System.IO.Stream;
#if ANDROID
using Android.Media;
#elif IOS || MACCATALYST
using AVFoundation;
using Foundation;
using UIKit;
#elif WINDOWS
using Windows.Media.Core;
using Windows.Media.Playback;
using Windows.Storage;
using Windows.Storage.Pickers;
#endif

namespace ISPU_Alarm.PL.Services;

internal sealed class MelodyAudio : IDisposable
{
    internal static string Root => Directory.CreateDirectory(Path.Combine(FileSystem.AppDataDirectory, "Melodies")).FullName;
    internal static string Normalize(string value)
    {
        string path = value.Trim().Trim('"');
        if (path.Contains("://", StringComparison.Ordinal) && Uri.TryCreate(path, UriKind.Absolute, out var uri))
        {
            if (!uri.IsFile) return path;
            path = uri.LocalPath;
        }
        return path.Replace('\\', Path.DirectorySeparatorChar).Replace('/', Path.DirectorySeparatorChar);
    }

    internal static string Resolve(string path)
    {
        path = Normalize(path);
        return Path.IsPathRooted(path) ? path : Path.Combine(Root, path);
    }

    private static void Selected(AudioSelection result, FileResult file)
    {
        if (!AudioSelection.Allowed(file.FileName)) { result.Skip(); return; }
        string path = Normalize(file.FullPath ?? "");
        bool local = Path.IsPathFullyQualified(path);
        long? size = null;
        if (local)
        {
            try { size = new FileInfo(path).Length; }
            catch (IOException) { }
            catch (UnauthorizedAccessException) { }
        }
        result.Add(file.FileName, file.OpenReadAsync, local ? Path.GetDirectoryName(path) ?? "" : path, size);
    }

    internal static Task<AudioSelection> FromText(string directory, string file, bool many, CancellationToken token) => Task.Run(() =>
    {
        directory = Normalize(directory);
        file = Normalize(file);
        if (file.Length == 0 && !many) throw new AppErrorException(AppErrorCode.AUDIO_FILE_REQUIRED);
        string path = Path.IsPathFullyQualified(file) ? file : Path.Combine(directory, file);
        if (!Path.IsPathFullyQualified(path))
            throw new AppErrorException(AppErrorCode.FULL_PATH_REQUIRED);
        path = Path.GetFullPath(path);
        var result = new AudioSelection();
        if (file.Length != 0) result.AddLocal(path);
        else
            foreach (var item in Directory.EnumerateFiles(path))
            {
                token.ThrowIfCancellationRequested();
                result.AddLocal(item);
            }
        return result;
    }, token);

    private static readonly HashSet<string> NonAudio = new(StringComparer.OrdinalIgnoreCase)
    {
        ".exe", ".msi", ".msix", ".dll", ".bat", ".cmd", ".ps1", ".apk", ".dmg", ".deb", ".iso",
        ".zip", ".rar", ".7z", ".gz", ".tar", ".pdf", ".doc", ".docx", ".xls", ".xlsx", ".ppt", ".pptx",
        ".txt", ".html", ".jpg", ".jpeg", ".png", ".gif", ".webp", ".bmp", ".svg"
    };

    internal static List<FileInfo> UnusedCopies(string[] references)
    {
        var directory = new DirectoryInfo(Root);
        if ((directory.Attributes & System.IO.FileAttributes.ReparsePoint) != 0) return [];
        var keep = references.Select(path => Path.GetFileName(Normalize(path))).ToHashSet(StringComparer.OrdinalIgnoreCase);
        return directory.EnumerateFiles().Where(f =>
            NonAudio.Contains(f.Extension) && f.Name.Length == 32 + f.Extension.Length &&
            Guid.TryParseExact(Path.GetFileNameWithoutExtension(f.Name), "N", out _) &&
            !keep.Contains(f.Name) && (f.Attributes & System.IO.FileAttributes.ReparsePoint) == 0).ToList();
    }

    internal static int CleanCopies(List<FileInfo> confirmed, string[] references, CancellationToken token)
    {
        var current = UnusedCopies(references).ToDictionary(f => f.Name, StringComparer.Ordinal);
        int removed = 0;
        foreach (var file in confirmed)
        {
            token.ThrowIfCancellationRequested();
            if (!current.TryGetValue(file.Name, out var candidate)) continue;
            try
            {
                if (file.Length != candidate.Length || file.LastWriteTimeUtc != candidate.LastWriteTimeUtc) continue;
                candidate.Delete();
                removed++;
            }
            catch (IOException) { }
            catch (UnauthorizedAccessException) { }
        }
        return removed;
    }

    internal static void Remove(string path)
    {
        if (Path.GetFileName(path) != path || !Guid.TryParseExact(Path.GetFileNameWithoutExtension(path), "N", out _)) return;
        try { File.Delete(Resolve(path)); }
        catch (IOException) { }
        catch (UnauthorizedAccessException) { }
    }

    internal static async Task<AudioSelection?> Pick(bool many, CancellationToken token)
    {
        var result = new AudioSelection();
        var options = new PickOptions
        {
            PickerTitle = UiMessages.PickAudioFiles,
            FileTypes = new FilePickerFileType(new Dictionary<DevicePlatform, IEnumerable<string>>
            {
                [DevicePlatform.Android] = ["audio/*"],
                [DevicePlatform.iOS] = ["public.audio"],
                [DevicePlatform.MacCatalyst] = ["public.audio"],
                [DevicePlatform.WinUI] = AudioSelection.Extensions
            })
        };
        if (many)
        {
            var files = (await FilePicker.Default.PickMultipleAsync(options)).ToList();
            if (files.Count == 0) return null;
            foreach (var file in files)
            {
                token.ThrowIfCancellationRequested();
                Selected(result, file);
            }
        }
        else
        {
            var file = await FilePicker.Default.PickAsync(options);
            if (file == null) return null;
            Selected(result, file);
        }
        return result;
    }

    internal static async Task<AudioSelection?> Folder(CancellationToken token)
    {
#if ANDROID
        return await ((MainActivity)Platform.CurrentActivity!).PickAudioFolder(token);
#elif WINDOWS
        var picker = new FolderPicker();
        picker.FileTypeFilter.Add("*");
        var window = Application.Current!.Windows.First().Handler!.PlatformView;
        WinRT.Interop.InitializeWithWindow.Initialize(picker, WinRT.Interop.WindowNative.GetWindowHandle(window));
        var folder = await picker.PickSingleFolderAsync();
        if (folder == null) return null;
        if (!string.IsNullOrEmpty(folder.Path) && Directory.Exists(folder.Path))
        {
            try { return await FromText(folder.Path, "", true, token); }
            catch (UnauthorizedAccessException) { }
        }
        var result = new AudioSelection();
        uint offset = 0;
        while (true)
        {
            token.ThrowIfCancellationRequested();
            var page = await folder.GetFilesAsync(Windows.Storage.Search.CommonFileQuery.DefaultQuery, offset, 128);
            if (page.Count == 0) break;
            offset += (uint)page.Count;
            foreach (var file in page)
            {
                token.ThrowIfCancellationRequested();
                if (!AudioSelection.Allowed(file.Name)) { result.Skip(); continue; }
                long? size = null;
                try { size = (long)(await file.GetBasicPropertiesAsync()).Size; }
                catch (Exception e) when (e is IOException or UnauthorizedAccessException) { }
                result.Add(file.Name, () => file.OpenStreamForReadAsync(), folder.Path, size);
            }
        }
        return result;
#elif IOS || MACCATALYST
        var result = new TaskCompletionSource<NSUrl?>(TaskCreationOptions.RunContinuationsAsynchronously);
        using var picker = new UIDocumentPickerViewController(["public.folder"], UIDocumentPickerMode.Open);
        picker.ModalPresentationStyle = UIModalPresentationStyle.FullScreen;
        picker.DidPickDocumentAtUrls += (_, e) => result.TrySetResult(e.Urls.FirstOrDefault());
        picker.WasCancelled += (_, _) => result.TrySetResult(null);
        await Platform.GetCurrentUIViewController()!.PresentViewControllerAsync(picker, true);
        var url = await result.Task;
        if (url?.Path == null) return null;
        bool access = url.StartAccessingSecurityScopedResource();
        try
        {
            return await Task.Run(() =>
            {
                var selection = new AudioSelection();
                foreach (var path in Directory.EnumerateFiles(url.Path))
                {
                    token.ThrowIfCancellationRequested();
                    selection.AddLocal(path, () =>
                    {
                        bool opened = url.StartAccessingSecurityScopedResource();
                        try { return Task.FromResult<Stream>(File.OpenRead(path)); }
                        finally { if (opened) url.StopAccessingSecurityScopedResource(); }
                    });
                }
                return selection;
            }, token);
        }
        finally { if (access) url.StopAccessingSecurityScopedResource(); }
#else
        throw new PlatformNotSupportedException();
#endif
    }

    internal static async Task<string> Import(AudioSource source, CancellationToken token)
    {
        token.ThrowIfCancellationRequested();
        if (!AudioSelection.Allowed(source.Name)) throw new AppErrorException(AppErrorCode.UNSUPPORTED_EXTENSION);
        string file = Guid.NewGuid().ToString("N") + Path.GetExtension(source.Name).ToLowerInvariant();
        string scratch = Directory.CreateDirectory(Path.Combine(FileSystem.CacheDirectory, "MelodyCheck")).FullName;
        string temporary = Path.Combine(scratch, file);
        try
        {
            await Task.Run(async () =>
            {
                await using var input = await source.Open();
                var header = new byte[16];
                int length = await input.ReadAtLeastAsync(header.AsMemory(), header.Length, false, token);
                if (length != header.Length || !AudioSelection.AudioHeader(header))
                    throw new AppErrorException(AppErrorCode.INVALID_AUDIO_CONTENT);
                await using var output = new FileStream(temporary, FileMode.CreateNew, FileAccess.Write, FileShare.None, 81920, true);
                await output.WriteAsync(header.AsMemory(), token);
                await input.CopyToAsync(output, 81920, token);
                if (source.Length is long expected && output.Length != expected)
                    throw new AppErrorException(AppErrorCode.AUDIO_SIZE_CHANGED);
            }, token);

            token.ThrowIfCancellationRequested();
            using (var test = new MelodyAudio()) await test.Open(temporary, token);
            token.ThrowIfCancellationRequested();
            // плеер Windows может освободить файл с небольшой задержкой
            for (int retry = 0; ; retry++)
            {
                try { File.Move(temporary, Resolve(file)); break; }
                catch (IOException) when (retry < 3) { await Task.Delay(100, token); }
            }
            return file;
        }
        finally
        {
            try { File.Delete(temporary); }
            catch (IOException) { }
            catch (UnauthorizedAccessException) { }
        }
    }

    private IDisposable? _player;
    private Action? _start;
    internal event Action? Finished;

    private async Task Open(string path, CancellationToken token = default)
    {
        if (!File.Exists(path)) throw new AppErrorException(AppErrorCode.AUDIO_UNAVAILABLE);
        var ready = new TaskCompletionSource<bool>(TaskCreationOptions.RunContinuationsAsynchronously);
#if ANDROID
        var player = new Android.Media.MediaPlayer();
        _player = player;
        player.Prepared += (_, _) =>
        {
            if (_player != player) return;
            try
            {
                var tracks = player.GetTrackInfo();
                ready.TrySetResult(player.Duration > 0 && player.VideoWidth == 0 &&
                    tracks?.Any(t => t.TrackType == MediaTrackType.Audio) == true &&
                    !tracks.Any(t => t.TrackType == MediaTrackType.Video));
            }
            catch (Exception e) { ready.TrySetException(e); }
        };
        player.Error += (_, e) => { e.Handled = true; if (!ready.TrySetResult(false)) Finished?.Invoke(); };
        player.Completion += (_, _) => Finished?.Invoke();
        player.SetDataSource(path);
        player.PrepareAsync();
        _start = player.Start;
#elif WINDOWS
        var player = new MediaPlayer { AutoPlay = false };
        _player = player;
        var item = new MediaPlaybackItem(MediaSource.CreateFromStorageFile(await StorageFile.GetFileFromPathAsync(path)));
        player.MediaOpened += (_, _) =>
        {
            if (_player != player) return;
            try
            {
                ready.TrySetResult(item.AudioTracks.Count > 0 && item.VideoTracks.Count == 0 &&
                    player.PlaybackSession.NaturalDuration > TimeSpan.Zero);
            }
            catch (Exception e) { ready.TrySetException(e); }
        };
        player.MediaFailed += (_, _) => { if (!ready.TrySetResult(false)) Finished?.Invoke(); };
        player.MediaEnded += (_, _) => Finished?.Invoke();
        player.Source = item;
        _start = player.Play;
#elif IOS || MACCATALYST
        using var url = NSUrl.FromFilename(path);
        using var asset = AVAsset.FromUrl(url);
        if (asset.TracksWithMediaType("vide").Length > 0) throw new InvalidDataException();
        var player = AVAudioPlayer.FromUrl(url) ?? throw new InvalidDataException();
        _player = player;
        player.FinishedPlaying += (_, _) => Finished?.Invoke();
        ready.TrySetResult(player.Duration > 0 && player.PrepareToPlay());
        _start = () => { if (!player.Play()) throw new InvalidDataException(); };
#endif
        if (!await ready.Task.WaitAsync(TimeSpan.FromSeconds(15), token))
            throw new AppErrorException(AppErrorCode.UNSUPPORTED_AUDIO);
    }

    internal async Task Play(string? file)
    {
        string path = file == null ? DefaultSignal() : Resolve(file);
        await Open(path);
        if (_player != null) _start?.Invoke();
    }

    private static string DefaultSignal()
    {
        string path = Path.Combine(FileSystem.CacheDirectory, "alarm-preview.wav");
        using var writer = new BinaryWriter(File.Create(path));
        writer.Write("RIFF"u8);
        writer.Write(36 + 32000);
        writer.Write("WAVEfmt "u8);
        writer.Write(16);
        writer.Write((short)1);
        writer.Write((short)1);
        writer.Write(16000);
        writer.Write(32000);
        writer.Write((short)2);
        writer.Write((short)16);
        writer.Write("data"u8);
        writer.Write(32000);
        for (int i = 0; i < 16000; i++)
            writer.Write((short)(i % 8000 < 4800 ? 5000 * Math.Sin(2 * Math.PI * 880 * i / 16000) : 0));
        return path;
    }

    public void Dispose()
    {
#if ANDROID
        (_player as Android.Media.MediaPlayer)?.Release();
#elif IOS || MACCATALYST
        (_player as AVAudioPlayer)?.Stop();
#endif
        _player?.Dispose();
        _player = null;
    }
}
