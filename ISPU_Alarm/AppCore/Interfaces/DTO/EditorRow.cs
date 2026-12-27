using Col = ISPU_Alarm.AppCore.Interfaces.DTO.EditorRowKeys;

namespace ISPU_Alarm.AppCore.Interfaces.DTO;

// Поля формы, фильтры, предпросмотр и совместимые с прежними версиями черновики.
public sealed class EditorRow : Dictionary<string, string>
{
    public EditorRow() { }
    public EditorRow(IDictionary<string, string> values) : base(values) { }
    public string Get(string key, string fallback = "") => TryGetValue(key, out var value) ? value : fallback;
    public int Number(string key) => int.TryParse(Get(key), out int n) ? n : 0;
    public int Id => Number(Col.Id);
    public string[] List(string key) => Get(key).Split('|', StringSplitOptions.RemoveEmptyEntries);
}
