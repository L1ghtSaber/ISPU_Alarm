using System.Text.Json;
using System.Text.Json.Serialization;
using ISPU_Alarm.PL.Interfaces;
using Microsoft.Maui.Networking;
using Microsoft.Maui.Storage;

namespace ISPU_Alarm.PL.Services;

internal sealed class DownloadEnvironment : IDownloadEnvironment
{
    private const string Key = "schedule.download.";

    public bool Offline => Connectivity.Current.NetworkAccess is NetworkAccess.None or NetworkAccess.Local;

    public IReadOnlyList<string> ReadTypes()
    {
        try
        {
            var json = Preferences.Default.Get(Key + "types", "");
            if (string.IsNullOrWhiteSpace(json)) return [];
            return JsonSerializer.Deserialize(json, DownloadJson.Default.Types) ?? [];
        }
        catch (Exception ex)
        {
            System.Diagnostics.Debug.WriteLine(ex);
            return [];
        }
    }

    public void SaveTypes(IReadOnlyList<string> types)
    {
        if (types.Count == 0) return;
        string json = JsonSerializer.Serialize(types.ToArray(), DownloadJson.Default.Types);
        Preferences.Default.Set(Key + "types", json);
    }

    public DownloadSelection Restore(bool ownTeacher, string ownTarget)
    {
        var preferences = Preferences.Default;
        bool restore = preferences.Get(Key + "profile", "") == $"{ownTeacher}|{ownTarget}";
        return new(preferences.Get(Key + "type", "постоянное"),
            restore ? preferences.Get(Key + "teacher", ownTeacher) : ownTeacher,
            restore ? preferences.Get(Key + "target", ownTarget) : ownTarget);
    }

    public void Remember(bool ownTeacher, string ownTarget, DownloadSelection selection)
    {
        var preferences = Preferences.Default;
        preferences.Set(Key + "profile", $"{ownTeacher}|{ownTarget}");
        preferences.Set(Key + "type", selection.Type);
        preferences.Set(Key + "teacher", selection.IsTeacher);
        preferences.Set(Key + "target", selection.Target);
    }
}

[JsonSerializable(typeof(string[]), TypeInfoPropertyName = "Types")]
internal partial class DownloadJson : JsonSerializerContext { }
