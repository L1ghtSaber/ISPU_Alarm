namespace ISPU_Alarm.AppCore.Interfaces.DTO;

public class EditorState
{
    public const string Lesson = "Занятие", Personal = "Личное событие", Alarm = "Будильник",
        Sleep = "Запись о сне", Homework = "Запись о д/з", Game = "Игровая запись",
        Download = "Загрузка расписания", Teacher = "Преподаватель", Room = "Аудитория",
        Group = "Группа / подгруппа", Subject = "Предмет", Tune = "Мелодия";
    public const string One = "Одна запись", Filter = "По фильтру", All = "Все записи", Generate = "По параметрам";
    public static readonly string[] Days = ["ПН", "ВТ", "СР", "ЧТ", "ПТ", "СБ", "ВС"];
    public static readonly string[] Pairs = ["1 (08:00-09:35)", "2 (09:50-11:25)", "3 (11:40-13:15)",
        "4 (14:00-15:35)", "5 (15:50-17:25)", "6 (17:40-19:15)", "7 (19:25-21:00)"];
    public static readonly string[] Types = ["лек.", "сем.", "лаб.", "пр.", "зач.", "экз.", "конс.",
        "к.раб.", "к.пр.", "практ.", "др.", "д.зач."];
    protected static readonly string[] Names = [Lesson, Personal, Alarm, Tune, Sleep, Homework, Game, Download,
        Teacher, Room, Group, Subject];

    protected sealed class Draft(string mode)
    {
        public string Mode = mode;
        public readonly Dictionary<string, string> Values = [];
    }

    protected readonly Dictionary<(int, string), Draft> _drafts = [];
    private readonly string[] _last = [Lesson, Lesson, Alarm, Sleep];
    public int Tab { get; private set; } = 2;
    public string Entity => _last[Tab];
    public string[] Entities => Names.Where(n => ModesFor(n).Length > 0).ToArray();
    public string[] Modes => ModesFor(Entity);
    public bool TeacherOwner => Get("Кто") == Teacher;
    public string OwnerKey => "Владелец/" + Get("Кто", "Группа");
    public bool Single => Mode == One;
    public bool Reading => Tab == 3;
    public bool Adding => Tab == 2;
    public bool Changing => Tab == 1;
    public bool Deleting => Tab == 0;
    protected Draft Current => _drafts[(Tab, Entity)];
    public string Mode { get => Current.Mode; set => Current.Mode = value; }
    public string Get(string key, string fallback = "") => Current.Values.GetValueOrDefault(key, fallback);
    public void Set(string key, string value) => Current.Values[key] = value;
    public void Reset() => _drafts[(Tab, Entity)] = new Draft(Mode);
    public string[] Items(string key) => Get(key).Split('|', StringSplitOptions.RemoveEmptyEntries);

    private string[] ModesFor(string name) => Tab switch
    {
        0 => name == Game ? [All] : [One, Filter, All],
        3 => name is Lesson or Personal or Alarm or Download ? [] : [Filter, All],
        _ when name is Game or Download => [],
        1 when name is Lesson or Personal or Alarm or Tune or Sleep or Homework => [One, Filter],
        2 when name is Alarm or Tune or Sleep or Homework => [One, Generate],
        _ => [One]
    };

    public void Select(int tab, string? entity = null)
    {
        Tab = tab;
        if (entity != null && Entities.Contains(entity)) _last[tab] = entity;
        _drafts.TryAdd((Tab, Entity), new Draft(Adding && Entity == Alarm ? Generate : Modes[0]));
    }

    public static readonly string[] Frequency = ["Ежедневно", "Еженедельно", "Ежемесячно", "Ежегодно"];
    public static readonly string[] Kinds = ["Самост.", "К событию", "К первой паре", "Подъём", "Начало д/з"];
    public static string TimeText(int value) => $"{value / 60:00}:{value % 60:00}";
    public bool Initialized => _drafts.Count != 0;
}
