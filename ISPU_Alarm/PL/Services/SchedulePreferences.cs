using System.Text.Json;
using System.Text.Json.Serialization;
using ISPU_Alarm.PL.Interfaces;

namespace ISPU_Alarm.PL.Services;

internal sealed class SchedulePreferences : ISchedulePreferences
{
    private static string Key(bool teacher, string name, int? semester) => $"schedule.view.{semester}.{teacher}.{name}";

    public ScheduleSelection? Read(bool teacher, string name, int? semester)
    {
        try
        {
            string value = Preferences.Default.Get(Key(teacher, name, semester), "");
            return value.Length == 0 ? null : JsonSerializer.Deserialize(value, ScheduleJson.Default.ScheduleSelection);
        }
        catch (Exception ex)
        {
            System.Diagnostics.Debug.WriteLine(ex);
            return null;
        }
    }

    public void Save(bool teacher, string name, int? semester, ScheduleSelection selection)
    {
        try
        {
            Preferences.Default.Set(Key(teacher, name, semester),
                JsonSerializer.Serialize(selection, ScheduleJson.Default.ScheduleSelection));
        }
        catch (Exception ex)
        {
            System.Diagnostics.Debug.WriteLine(ex);
        }
    }
}

[JsonSerializable(typeof(ScheduleSelection))]
internal partial class ScheduleJson : JsonSerializerContext { }
