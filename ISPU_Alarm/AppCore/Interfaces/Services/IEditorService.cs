using ISPU_Alarm.AppCore.Interfaces.DTO;
using ISPU_Alarm.AppCore.Enums;

namespace ISPU_Alarm.AppCore.Interfaces.Services;

public interface IEditorService
{
    IEditorState State { get; }
    IReadOnlyList<EditorRow> Rows(EditorEntity entity);
    string[] NamesOf(EditorEntity entity);
    QuestionnaireDto Profile { get; }
    IReadOnlyList<TimeslotDto> Slots { get; }
    string[] Pairs { get; }
    string[] Days { get; }
    string[] Types { get; }
    string[] Categories { get; }
    IReadOnlyList<SemesterDto> Terms { get; }
    string[] GamesList { get; }
    EditorRow Values { get; }
    string? SelectedTune { get; }
    int Advance { get; }
    int DataRevision { get; }
    void Reload();
    void SelectRow(EditorRow row);
    void Persist();
    string[] ReferencedMelodyPaths();
    IReadOnlyList<EditorRow> Plan { get; }
    int Found { get; }
    int Skipped { get; }
    IEnumerable<EditorRow> Related(EditorEntity entity, EditorRow r);
    bool Own { get; }
    DateTime? First(DateTime day);
    DateTime? FirstPersonalDate();
    DateTime? Next(EditorRow r);
    void Build(string[] fields);
    List<string> Save();
    IEnumerable<(EditorEntity Entity, string Name)> Missing(EditorRow r);
}
