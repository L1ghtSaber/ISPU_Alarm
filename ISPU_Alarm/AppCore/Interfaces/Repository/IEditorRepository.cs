using ISPU_Alarm.AppCore.Interfaces.DTO;
using ISPU_Alarm.AppCore.Enums;

namespace ISPU_Alarm.AppCore.Interfaces.Repository;

public interface IEditorRepository
{
    bool IsSnapshotCurrent();
    void Transaction(Action body, bool snapshot = false, bool check = false);
    List<EditorRow> Events();
    List<EditorRow> Profile();
    List<EditorRow> Semesters();
    List<EditorRow> Categories();
    List<EditorRow> Games();
    List<EditorRow> Melodies();
    List<EditorRow> Units();
    List<EditorRow> Teachers();
    List<EditorRow> Rooms();
    List<EditorRow> Subjects();
    List<EditorRow> SleepRecords();
    List<EditorRow> HomeworkRecords();
    List<EditorRow> GameRecords();
    List<EditorRow> Downloads();
    List<EditorRow> Pauses();
    List<EditorRow> Exceptions();
    void SaveState(int action, EditorEntity entity, EditorScope mode);
    void SaveDraft(int action, EditorEntity entity, EditorScope mode, string json);
    List<EditorRow> Drafts();
    List<EditorRow> State();
    void SetMelody(int alarmId, int? melodyId);
    void AddMelody(string title, string fileName, string path);
    void ChangeMelody(string title, string fileName, string path, int id);
    void AddName(EditorEntity entity, string name);
    void ChangeName(EditorEntity entity, string name, int id);
    void ClearDraft(int action, EditorEntity entity);
    List<EditorRow> Replacements(int id);
    void DeleteEvent(long id);
    void DeleteRecord(EditorEntity entity, int id);
    void AddDiary(EditorEntity entity, string day, string? start, string? end, int duration);
    void ChangeDiary(EditorEntity entity, string day, string? start, string? end, int duration, int id);
    int GetOrCreateSemester(int startYear, int term);
    void AddEvent(string kind, string title, string description, bool enabled);
    long LastId();
    void ResetAnchor(int id);
    void ChangeEvent(string title, string description, bool enabled, int id);
    void DeleteTiming(int id);
    void SaveAlarm(int id, AlarmMode mode, int? semester, bool profile, int? days, string? fromDate,
        string? throughDate, int? anchor, int offset, bool game, bool sound, int? melody,
        bool vibration, bool repeat, int? interval, int? count, int? snooze, bool flashlight);
    void AddTiming(int id, string start, string? end);
    void AddRecurring(int id, string frequency, int interval, string start, string? until, int? days, int time,
        int? end, int? nextDay);
    void AddPause(string scope, int? id, string start, string end);
    long Replacement(int id, string start);
    void SetException(int id, string start, string action, int? replacement);
    void DeletePauses(int id);
    void ClearExceptions(int id);
    void AddUnit(string year, string name, string? sub, string full);
    void ChangeUnit(string year, string name, string? sub, string full, int id);
    long FindReference(EditorEntity entity, string name);
    void SaveLesson(int id, int pair, int day, int week, string kind, int? subject, string note);
    void ClearSchedule(int id);
    void ClearMembers(EditorEntity entity, int id);
    void AddMember(EditorEntity entity, int id, int member);
    List<EditorRow> Owners(int id);
    long FindSchedule(string entity, int term, string source, int category, string owner);
    void AddSchedule(string entity, int term, string source, int category, string owner);
    void AddScheduleLesson(long schedule, int id, string? date);
}
