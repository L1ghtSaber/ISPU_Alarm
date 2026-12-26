using ISPU_Alarm.AppCore.Interfaces.DTO;

namespace ISPU_Alarm.AppCore.Interfaces.Services;

public interface IEditorService
{
    EditorState State { get; }
    List<EditorRow> Rows(string entity);
    string[] NamesOf(string entity);
    EditorRow Profile { get; }
    string[] Categories { get; }
    string[] Terms { get; }
    string[] GamesList { get; }
    EditorRow Values { get; }
    string[] Tunes { get; }
    string TuneLabel { get; }
    int Advance { get; }
    int DataRevision { get; }
    void Reload();
    void SelectRow(EditorRow row);
    void Persist();
    string[] ReferencedMelodyPaths();
    List<EditorRow> Plan { get; }
    int Found { get; }
    int Skipped { get; }
    IEnumerable<EditorRow> Related(string entity, EditorRow r);
    bool Own { get; }
    DateTime? First(DateTime day);
    DateTime? FirstPersonalDate();
    DateTime? Next(EditorRow r);
    void Build(string[] fields);
    List<string> Save();
    IEnumerable<(string Entity, string Name)> Missing(EditorRow r);
}
