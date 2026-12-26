using ISPU_Alarm.AppCore.Interfaces.Services;
using ISPU_Alarm.AppCore.Interfaces.DTO;
using static ISPU_Alarm.AppCore.Interfaces.DTO.EditorState;
using EventKind = ISPU_Alarm.AppCore.DomainModel.EventKind;

namespace ISPU_Alarm.PL.ViewModels;

internal sealed class EditorViewModel(IEditorService service)
{
    public static readonly string[] Titles = ["(Удаление)", "(Изменение)", "(Добавление)", "(Просмотр)"];
    public static readonly string[] Icons = ["action_delete.png", "nav_edit.png", "action_add.png", "action_view.png"];

    internal IEditorService Data => service;
    internal EditorState State => service.State;
    private readonly Dictionary<(int, string), EditorRequest> _requests = [];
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
            State.Set("Источник", ownSchedule ? "Анкета и расписание" : "Анкета");
        }
        if (request == null) return;
        State.Select(request.Mode switch { EditorMode.CREATE => 2, EditorMode.UPDATE => 1, _ => 0 },
            request.Kind switch { EventKind.LESSON => Lesson, EventKind.PERSONAL => Personal, _ => Alarm });
        State.Mode = One;
        State.Reset();
        Attach(request);
        State.Set("Дата", request.Start.ToString("dd.MM.yyyy"));
        State.Set("Время", request.Start.ToString("HH:mm"));
        State.Set("Начало", State.Get("Время"));
        State.Set("Конец", request.End.ToString("HH:mm"));
        State.Set("День", Days[((int)request.Start.DayOfWeek + 6) % 7]);
        if (request.Personal?.Title is { } name) State.Set("Название", name);
        if (request.Alarm?.Title is { } alarm) State.Set("Название", alarm);
        State.Set("Описание", request.Personal?.Description ?? "");
        State.Set("Запись", request.Lesson?.Subject ?? State.Get("Название"));
        if (request.Pair is short pair && pair >= 1 && pair <= Pairs.Length) State.Set("Пара", Pairs[pair - 1]);
        if (request.ScheduleType is { } kind) State.Set("Вид расписания", kind);
        State.Set("Кто", request.IsTeacher ? Teacher : "Группа");
        if (request.Owner is { } owner)
        {
            State.Set(State.OwnerKey, owner.Name);
            State.Set(request.IsTeacher ? "Преподаватели" : "Группы", owner.Name);
        }
        if (request.Lesson is not { } lesson) return;
        State.Set("Группы", string.Join("|", lesson.Groups));
        State.Set("Преподаватели", string.Join("|", lesson.Teachers));
        State.Set("Предмет", lesson.Subject);
        State.Set("Тип", lesson.Kind);
        State.Set("Аудитории", string.Join("|", lesson.Room.Split(',', StringSplitOptions.TrimEntries | StringSplitOptions.RemoveEmptyEntries)));
        State.Set("Примечание", lesson.Note);
    }
}
