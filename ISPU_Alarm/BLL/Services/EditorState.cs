using ISPU_Alarm.AppCore.Helpers;
using ISPU_Alarm.AppCore.Interfaces.DTO;
using ISPU_Alarm.AppCore.Enums;
using ISPU_Alarm.AppCore.Interfaces.Services;
using Key = ISPU_Alarm.AppCore.Interfaces.DTO.EditorFieldKeys;
using Opt = ISPU_Alarm.AppCore.Interfaces.DTO.EditorOptionCodes;

namespace ISPU_Alarm.BLL.Services;

internal sealed class EditorState : IEditorState
{
    private static readonly EditorEntity[] Names = [EditorEntity.LESSON, EditorEntity.PERSONAL, EditorEntity.ALARM, EditorEntity.TUNE, EditorEntity.SLEEP, EditorEntity.HOMEWORK, EditorEntity.GAME, EditorEntity.DOWNLOAD,
        EditorEntity.TEACHER, EditorEntity.ROOM, EditorEntity.GROUP, EditorEntity.SUBJECT];

    internal sealed class Draft(EditorScope mode)
    {
        public EditorScope Mode = mode;
        public readonly Dictionary<string, string> Values = [];
    }

    private readonly Dictionary<(int, EditorEntity), Draft> _drafts = [];
    internal IReadOnlyDictionary<(int, EditorEntity), Draft> Drafts => _drafts;
    private readonly EditorEntity[] _last = [EditorEntity.LESSON, EditorEntity.LESSON, EditorEntity.ALARM, EditorEntity.SLEEP];
    public int Tab { get; private set; } = 2;
    public EditorEntity Entity => _last[Tab];
    public EditorEntity[] Entities => Names.Where(n => ModesFor(n).Length > 0).ToArray();
    public EditorScope[] Modes => ModesFor(Entity);
    public bool TeacherOwner => Get(Key.Role) == Opt.Teacher;
    public string OwnerKey => Key.OwnerPrefix + Get(Key.Role, Opt.Group);
    public bool Single => Mode == EditorScope.ONE;
    public bool Reading => Tab == 3;
    public bool Adding => Tab == 2;
    public bool Changing => Tab == 1;
    public bool Deleting => Tab == 0;
    internal Draft Current => _drafts[(Tab, Entity)];
    public EditorScope Mode { get => Current.Mode; set => Current.Mode = value; }
    public string Get(string key, string fallback = "") => Current.Values.GetValueOrDefault(key, fallback);
    public void Set(string key, string value) => Current.Values[key] = value;
    public void Reset() => _drafts[(Tab, Entity)] = new Draft(Mode);
    public string[] Items(string key) => Get(key).Split('|', StringSplitOptions.RemoveEmptyEntries);

    private EditorScope[] ModesFor(EditorEntity name) => Tab switch
    {
        0 => name == EditorEntity.GAME ? [EditorScope.ALL] : [EditorScope.ONE, EditorScope.FILTER, EditorScope.ALL],
        3 => name is EditorEntity.LESSON or EditorEntity.PERSONAL or EditorEntity.ALARM or EditorEntity.DOWNLOAD ? [] : [EditorScope.FILTER, EditorScope.ALL],
        _ when name is EditorEntity.GAME or EditorEntity.DOWNLOAD => [],
        1 when name is EditorEntity.LESSON or EditorEntity.PERSONAL or EditorEntity.ALARM or EditorEntity.TUNE or EditorEntity.SLEEP or EditorEntity.HOMEWORK => [EditorScope.ONE, EditorScope.FILTER],
        2 when name is EditorEntity.ALARM or EditorEntity.TUNE or EditorEntity.SLEEP or EditorEntity.HOMEWORK => [EditorScope.ONE, EditorScope.GENERATE],
        _ => [EditorScope.ONE]
    };

    public void Select(int tab, EditorEntity? entity = null)
    {
        Tab = tab;
        if (entity is { } selected && Names.Contains(selected) && ModesFor(selected).Length > 0) _last[tab] = selected;
        _drafts.TryAdd((Tab, Entity), new Draft(Adding && Entity == EditorEntity.ALARM ? EditorScope.GENERATE : Modes[0]));
    }

    internal static EditorEntity AnchorEntity(EditorRow row) => EditorEntityCodes.Parse(row.Get(Key.AnchorKind, Opt.Lesson))
        ?? throw new KeyNotFoundException();

    public bool Initialized => _drafts.Count != 0;
}
