using Col = ISPU_Alarm.AppCore.Interfaces.DTO.EditorRowKeys;
using Key = ISPU_Alarm.AppCore.Interfaces.DTO.EditorFieldKeys;
using Opt = ISPU_Alarm.AppCore.Interfaces.DTO.EditorOptionCodes;
using Ui = ISPU_Alarm.Resources.Strings.Editor;
using ISPU_Alarm.AppCore.Enums;
using ISPU_Alarm.AppCore.Interfaces.Services;
using ISPU_Alarm.AppCore.Interfaces.DTO;
using static ISPU_Alarm.AppCore.Helpers.EditorFormats;

namespace ISPU_Alarm.PL.ViewModels;

internal sealed class EditorViewModel(IEditorService service)
{
    public static readonly string[] Titles = [Ui.DeleteTab, Ui.EditTab, Ui.AddTab, Ui.ViewTab];
    public static readonly string[] Icons = ["action_delete.png", "nav_edit.png", "action_add.png", "action_view.png"];

    internal int DataRevision => service.DataRevision;
    internal EditorRow Values => service.Values;
    internal IReadOnlyList<TimeslotDto> Slots => service.Slots;
    internal string[] Pairs => service.Pairs;
    internal string[] Days => service.Days;
    internal string[] Types => service.Types;
    internal QuestionnaireDto Profile => service.Profile;
    internal bool Own => service.Own;
    internal int Advance => service.Advance;
    internal DateTime? FirstToday => service.First(DateTime.Today);
    internal DateTime? NextSignal() => service.Next(service.Values);
    internal DateTime? FirstPersonalDate() => service.FirstPersonalDate();

    internal IReadOnlyList<SemesterDto> Terms => service.Terms;
    internal string[] Categories => service.Categories;
    internal string[] GamesList => service.GamesList;
    internal string[] NamesOf(EditorEntity entity) => service.NamesOf(entity);
    internal IReadOnlyList<EditorRow> Tunes => service.Rows(EditorEntity.TUNE);
    internal string? SelectedTune => service.SelectedTune;
    internal string[] ReferencedMelodyPaths() => service.ReferencedMelodyPaths();
    internal int GameCount => service.Rows(EditorEntity.GAME).Count;
    internal int AlarmGames => service.Rows(EditorEntity.GAME).Count(r => r[Key.Purpose] != Opt.RegularGame);
    internal int RelatedCount(EditorRow row) => service.Related(State.Entity, row).Count();
    internal EditorRow? Find(int id) => service.Rows(State.Entity).FirstOrDefault(r => r.Id == id);
    internal EditorRow? Find(string label) => service.Rows(State.Entity).FirstOrDefault(r => r[Col.Label] == label);

    internal IReadOnlyList<EditorRow> Plan => service.Plan;
    internal int Found => service.Found;
    internal int Skipped => service.Skipped;
    internal IEnumerable<(EditorEntity Entity, string Name)> Missing() => Plan.SelectMany(service.Missing).Distinct();
    internal void Build(string[] fields) => service.Build(fields);
    internal void SelectRow(EditorRow row) => service.SelectRow(row);
    internal void Reload() => service.Reload();
    internal void Persist() => service.Persist();
    internal List<string> Save() => service.Save();

    internal string[] Records()
    {
        if (State.Entity is not (EditorEntity.DOWNLOAD or EditorEntity.LESSON)) return service.NamesOf(State.Entity);
        var rows = service.Rows(State.Entity).AsEnumerable();
        string owner = State.Get(State.OwnerKey);
        string role = State.Get(Key.Role, Opt.Group);
        string type = State.Get(Key.ScheduleType);
        string term = State.Get(Key.Semester);
        if (term is not ("" or Opt.Current)) rows = rows.Where(r => r.Get(Key.Semester) == term);
        if (type != "") rows = rows.Where(r => r.Get(Key.ScheduleType) == type);
        if (owner != "") rows = rows.Where(r => State.Entity == EditorEntity.DOWNLOAD ? r.Get(Col.Target) == owner :
            r.List(role == Opt.Teacher ? Key.Teachers : Key.Groups).Contains(owner));
        if (State.Entity == EditorEntity.LESSON && State.Deleting)
            foreach (string key in new[] { Key.Day, Key.Pair, Key.Week })
            {
                var selected = State.Get(key);
                if (selected != "") rows = rows.Where(r => r.Get(key) == selected);
            }
        return rows.Select(r => r[Col.Label]).ToArray();
    }

    internal IEditorState State => service.State;
    private readonly Dictionary<(int, EditorEntity), EditorRequest> _requests = [];
    internal EditorRequest? Request => _requests.GetValueOrDefault((State.Tab, State.Entity));
    internal void Attach(EditorRequest? request)
    {
        if (request == null) _requests.Remove((State.Tab, State.Entity));
        else _requests[(State.Tab, State.Entity)] = request;
    }

    public void Open(EditorRequest? request, bool ownSchedule)
    {
        if (!State.Initialized)
        {
            State.Select(2);
            State.Set(Key.Source, ownSchedule ? Opt.Schedule : Opt.Profile);
        }
        if (request == null) return;
        State.Select(request.Mode switch { EditorMode.CREATE => 2, EditorMode.UPDATE => 1, _ => 0 },
            request.Kind switch { EventKind.LESSON => EditorEntity.LESSON, EventKind.PERSONAL => EditorEntity.PERSONAL, _ => EditorEntity.ALARM });
        State.Mode = EditorScope.ONE;
        State.Reset();
        Attach(request);
        State.Set(Key.Date, request.Start.ToString("dd.MM.yyyy"));
        State.Set(Key.Time, request.Start.ToString("HH:mm"));
        State.Set(Key.Start, State.Get(Key.Time));
        State.Set(Key.End, request.End.ToString("HH:mm"));
        State.Set(Key.Day, Days[((int)request.Start.DayOfWeek + 6) % 7]);
        if (request.Personal?.Title is { } name) State.Set(Key.Title, name);
        if (request.Alarm?.Title is { } alarm) State.Set(Key.Title, alarm);
        State.Set(Key.Description, request.Personal?.Description ?? "");
        State.Set(Key.Record, request.Lesson?.Subject ?? State.Get(Key.Title));
        if (request.Pair is short pair && pair >= 1 && pair <= Pairs.Length) State.Set(Key.Pair, Pairs[pair - 1]);
        if (request.ScheduleType is { } kind) State.Set(Key.ScheduleType, kind);
        State.Set(Key.Role, request.IsTeacher ? Opt.Teacher : Opt.Group);
        if (request.Owner is { } owner)
        {
            State.Set(State.OwnerKey, owner.Name);
            State.Set(request.IsTeacher ? Key.Teachers : Key.Groups, owner.Name);
        }
        if (request.Lesson is not { } lesson) return;
        State.Set(Key.Groups, string.Join("|", lesson.Groups));
        State.Set(Key.Teachers, string.Join("|", lesson.Teachers));
        State.Set(Key.Subject, lesson.Subject);
        State.Set(Key.Type, lesson.Kind);
        State.Set(Key.Rooms, string.Join("|", lesson.Room.Split(',', StringSplitOptions.TrimEntries | StringSplitOptions.RemoveEmptyEntries)));
        State.Set(Key.Note, lesson.Note);
    }
}
