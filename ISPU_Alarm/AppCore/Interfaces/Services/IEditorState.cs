using ISPU_Alarm.AppCore.Enums;

namespace ISPU_Alarm.AppCore.Interfaces.Services;

public interface IEditorState
{
    bool Initialized { get; }
    int Tab { get; }
    EditorEntity Entity { get; }
    EditorEntity[] Entities { get; }
    EditorScope Mode { get; set; }
    EditorScope[] Modes { get; }

    bool TeacherOwner { get; }
    string OwnerKey { get; }
    bool Single { get; }
    bool Reading { get; }
    bool Adding { get; }
    bool Changing { get; }
    bool Deleting { get; }

    void Select(int tab, EditorEntity? entity = null);
    void Reset();
    string Get(string key, string fallback = "");
    void Set(string key, string value);
    string[] Items(string key);
}
