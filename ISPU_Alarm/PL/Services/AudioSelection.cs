using ISPU_Alarm.Resources.Strings;

namespace ISPU_Alarm.PL.Services;

internal sealed record AudioSource(string Name, Func<Task<Stream>> Open, string DirectoryName, long? Length);

internal sealed class AudioSelection
{
    internal static readonly string[] Extensions =
    [
        ".mp3", ".mp2", ".m4a", ".m4b", ".aac", ".adts", ".wav", ".wave", ".flac", ".wma",
        ".ogg", ".oga", ".opus", ".aif", ".aiff", ".aifc", ".alac", ".amr", ".awb", ".caf", ".au", ".ac3"
    ];

    internal List<AudioSource> Files { get; } = [];
    internal int Skipped { get; private set; }
    internal string Summary
    {
        get
        {
            int unknown = Files.Count(f => f.Length == null);
            double size = Files.Sum(f => (double)(f.Length ?? 0)) / (1024 * 1024);
            string total = unknown == 0 ? string.Format(UiMessages.AudioSize, size) :
                string.Format(UiMessages.AudioSizeWithUnknown, size, unknown);
            return string.Format(UiMessages.AudioSummary, Files.Count, Skipped, total);
        }
    }

    internal static bool Allowed(string name) =>
        !string.IsNullOrWhiteSpace(Path.GetFileNameWithoutExtension(name)) &&
        Extensions.Contains(Path.GetExtension(name), StringComparer.OrdinalIgnoreCase);

    internal void Skip() => Skipped++;

    internal void Add(string name, Func<Task<Stream>> open, string directory, long? size)
    {
        if (!Allowed(name) || size == 0) { Skip(); return; }
        Files.Add(new(name, open, directory, size is >= 0 ? size : null));
    }

    internal void AddLocal(string path, Func<Task<Stream>>? open = null)
    {
        var name = Path.GetFileName(path);
        if (!Allowed(name)) { Skip(); return; }
        try
        {
            var info = new FileInfo(path);
            if (!info.Exists || (info.Attributes & FileAttributes.ReparsePoint) != 0) { Skip(); return; }
            Add(name, open ?? (() => Task.FromResult<Stream>(File.OpenRead(path))), info.DirectoryName ?? "", info.Length);
        }
        catch (IOException) { Skip(); }
        catch (UnauthorizedAccessException) { Skip(); }
    }

    internal static bool AudioHeader(ReadOnlySpan<byte> data)
    {
        if (data.Length < 12) return false;
        if (data.StartsWith("RIFF"u8) || data.StartsWith("RF64"u8) || data.StartsWith("RIFX"u8))
            return data[8..].StartsWith("WAVE"u8);
        if (data.StartsWith("FORM"u8))
            return data[8..].StartsWith("AIFF"u8) || data[8..].StartsWith("AIFC"u8);
        return data.StartsWith("ID3"u8) || data.StartsWith("OggS"u8) || data.StartsWith("fLaC"u8)
            || data.StartsWith("#!AMR"u8) || data.StartsWith("caff"u8) || data.StartsWith(".snd"u8)
            || data[0] == 0xff && (data[1] & 0xe0) == 0xe0
            || data[0] == 0x0b && data[1] == 0x77
            || data.StartsWith(new byte[] { 0x30, 0x26, 0xb2, 0x75, 0x8e, 0x66, 0xcf, 0x11 })
            || data[0] == 0 && (data[4..].StartsWith("ftyp"u8) || data[4..].StartsWith("moov"u8)
                || data[4..].StartsWith("mdat"u8));
    }
}
