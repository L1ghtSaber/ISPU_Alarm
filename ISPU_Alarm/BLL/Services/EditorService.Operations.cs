using ISPU_Alarm.AppCore.Enums;
using ISPU_Alarm.AppCore.Interfaces.DTO;
using ISPU_Alarm.AppCore.Interfaces.Errors;

namespace ISPU_Alarm.BLL.Services;

internal sealed partial class EditorService
{
    // Выполняется внутри общей транзакции редактора, в том числе для замен.
    private void StoreLesson(LessonDto lesson, LessonDto? previous, bool replacement)
    {
        if (lesson.TeacherIds.Count == 0 && lesson.AcademicUnitIds.Count == 0)
            throw new AppInputException(AppErrorCode.LESSON_OWNER_REQUIRED);
        if (!lesson.SemesterId.HasValue) throw new AppInputException(AppErrorCode.SEMESTER_REQUIRED);

        // Перестановка элементов списка не меняет владельцев и не требует пересоздания связей.
        bool rebuild = replacement || previous == null ||
            previous.SemesterId != lesson.SemesterId || previous.ScheduleTypeId != lesson.ScheduleTypeId ||
            !previous.TeacherIds.ToHashSet().SetEquals(lesson.TeacherIds) ||
            !previous.AcademicUnitIds.ToHashSet().SetEquals(lesson.AcademicUnitIds);
        db.SaveLesson(lesson);
        if (!rebuild) return;
        var owners = db.Owners(lesson.Id);
        if (owners.Count == 0) throw new AppErrorException(AppErrorCode.LESSON_OWNER_REQUIRED);
        db.ClearSchedule(lesson.Id);
        foreach (var owner in owners) db.AttachLesson(lesson, owner);
    }

    private void StoreAlarm(AlarmDto alarm)
    {
        if (alarm.Mode == AlarmMode.EVENT && !alarm.AnchorEventId.HasValue)
            throw new AppInputException(AppErrorCode.ALARM_EVENT_REQUIRED);
        if (alarm.Mode == AlarmMode.FIRST_LESSON && !alarm.SemesterId.HasValue)
            throw new AppInputException(AppErrorCode.SEMESTER_REQUIRED);
        if (alarm.ThroughDate < alarm.FromDate)
            throw new AppInputException(AppErrorCode.INVALID_PERIOD_BOUNDS);
        if (alarm.RepeatEnabled && (alarm.RepeatIntervalSeconds is null or <= 0 ||
            alarm.RepeatMaxCount is null or <= 0 || alarm.SnoozeSeconds is <= 0))
            throw new AppInputException(AppErrorCode.INVALID_TIME_OR_DURATION);
        db.SaveAlarm(alarm);
    }
}
