using System.Data.Common;
using ISPU_Alarm.AppCore.Interfaces.Errors;
using ISPU_Alarm.Resources.Strings;

namespace ISPU_Alarm.PL.Helpers;

internal static class ErrorMessages
{
    internal static string Describe(Exception error)
    {
        if (error is AppErrorException known) return Describe(known.Error);

        System.Diagnostics.Debug.WriteLine(error);
        var cause = error.GetBaseException();
        if (error is DbException || cause is DbException) return UiMessages.StorageFailed;
        if (error is UnauthorizedAccessException || cause is UnauthorizedAccessException) return UiMessages.AccessDenied;
        return UiMessages.OperationFailed;
    }

    internal static string Describe(AppError error) => error.Code switch
    {
        AppErrorCode.INVALID_GROUP => UiMessages.InvalidGroup,
        AppErrorCode.INVALID_SUBGROUP => UiMessages.InvalidSubgroup,
        AppErrorCode.INVALID_TEACHER => UiMessages.InvalidTeacher,
        AppErrorCode.INVALID_INITIALS => UiMessages.InvalidInitials,
        AppErrorCode.INVALID_DATE => UiMessages.InvalidDate,
        AppErrorCode.INVALID_TIME_OR_DURATION => UiMessages.InvalidTimeOrDuration,
        AppErrorCode.REQUIRED_FIELD when error.Parameters is [string key] =>
            string.Format(UiMessages.RequiredField, EditorLabels.Field(key)),
        AppErrorCode.INVALID_PERIOD_BOUNDS => UiMessages.InvalidPeriodBounds,
        AppErrorCode.INVALID_INTERVAL => UiMessages.InvalidInterval,
        AppErrorCode.LINKED_ALARM_SHIFT_REQUIRED => UiMessages.LinkedAlarmShiftRequired,
        AppErrorCode.INVALID_ALARM_OFFSET => UiMessages.InvalidAlarmOffset,
        AppErrorCode.INVALID_PERIOD => UiMessages.InvalidPeriod,
        AppErrorCode.CHOOSE_WEEKDAYS => UiMessages.ChooseWeekdays,
        AppErrorCode.NO_RECORDS_TO_SAVE => UiMessages.NoRecordsToSave,
        AppErrorCode.SELECT_SEMESTER => UiMessages.SelectSemester,
        AppErrorCode.NO_CURRENT_SEMESTER => UiMessages.NoCurrentSemester,
        AppErrorCode.OWN_SCHEDULE_MISSING => UiMessages.OwnScheduleMissing,
        AppErrorCode.ALARM_EVENT_REQUIRED => UiMessages.AlarmEventRequired,
        AppErrorCode.MELODY_REQUIRED => UiMessages.MelodyRequired,
        AppErrorCode.INCONSISTENT_TIMES => UiMessages.InconsistentTimes,
        AppErrorCode.INVALID_GROUP_NAME => UiMessages.InvalidGroupName,
        AppErrorCode.LESSON_OWNER_REQUIRED => UiMessages.LessonOwnerRequired,
        AppErrorCode.ROLE_REQUIRED => UiMessages.RoleRequired,
        AppErrorCode.INVALID_PROFILE_DURATIONS => UiMessages.InvalidProfileDurations,
        AppErrorCode.INVALID_PROFILE_TIMES => UiMessages.InvalidProfileTimes,
        AppErrorCode.INCONSISTENT_PROFILE_TIMES => UiMessages.InconsistentProfileTimes,
        AppErrorCode.SEMESTER_NOT_FOUND => UiMessages.SemesterNotFound,
        AppErrorCode.CURRENT_SEMESTER_REQUIRED => UiMessages.CurrentSemesterRequired,
        AppErrorCode.SCHEDULE_TYPE_REQUIRED => UiMessages.ScheduleTypeRequired,
        AppErrorCode.AMBIGUOUS_SCHEDULE_HISTORY => UiMessages.AmbiguousScheduleHistory,
        AppErrorCode.NO_LESSONS_TO_SAVE => UiMessages.NoLessonsToSave,
        AppErrorCode.PARTIAL_CONFIRMATION_REQUIRED => UiMessages.PartialConfirmationRequired,
        AppErrorCode.DUPLICATE_SCHEDULE_POSITION => UiMessages.DuplicateSchedulePosition,
        AppErrorCode.INVALID_SCHEDULE_PERIOD => UiMessages.InvalidSchedulePeriod,
        AppErrorCode.INVALID_LESSON_TIMES => UiMessages.InvalidLessonTimes,
        AppErrorCode.SELECT_SUBGROUP => UiMessages.SelectSubgroup,
        AppErrorCode.LESSON_ID_NOT_FOUND when error.Parameters is [var value] =>
            string.Format(UiMessages.LessonIdNotFound, value),
        AppErrorCode.EVENT_NOT_LESSON => UiMessages.EventNotLesson,
        AppErrorCode.SEMESTER_REQUIRED => UiMessages.SemesterRequired,
        AppErrorCode.LESSON_NOT_FOUND => UiMessages.LessonNotFound,
        AppErrorCode.GROUP_OR_TEACHER_REQUIRED => UiMessages.GroupOrTeacherRequired,
        AppErrorCode.LESSON_TIME_REQUIRED => UiMessages.LessonTimeRequired,
        AppErrorCode.TEACHER_ID_NOT_FOUND when error.Parameters is [var value] =>
            string.Format(UiMessages.TeacherIdNotFound, value),
        AppErrorCode.CLASSROOM_ID_NOT_FOUND when error.Parameters is [var value] =>
            string.Format(UiMessages.ClassroomIdNotFound, value),
        AppErrorCode.GROUP_ID_NOT_FOUND when error.Parameters is [var value] =>
            string.Format(UiMessages.GroupIdNotFound, value),
        AppErrorCode.SUMMER_DATE => UiMessages.SummerDate,
        AppErrorCode.UNEXPECTED_SEMESTER => UiMessages.UnexpectedSemester,
        AppErrorCode.INVALID_SEMESTER_NUMBER => UiMessages.InvalidSemesterNumber,
        AppErrorCode.BULK_OPTIONS_MISSING when error.Parameters is [var value] =>
            string.Format(UiMessages.BulkOptionsMissing, value),
        AppErrorCode.SITE_KEY_MISSING when error.Parameters is [var value] =>
            string.Format(UiMessages.SiteKeyMissing, value),
        AppErrorCode.PERMANENT_SCHEDULE_MISSING => UiMessages.PermanentScheduleMissing,
        AppErrorCode.BULK_SELECTION_REJECTED when error.Parameters is [string[] path] =>
            string.Format(UiMessages.BulkSelectionRejected, string.Join(" / ", path)),
        AppErrorCode.UNEXPECTED_ROW_COUNT when error.Parameters is [var value] =>
            string.Format(UiMessages.UnexpectedRowCount, value),
        AppErrorCode.BULK_ROW_INCOMPLETE => UiMessages.BulkRowIncomplete,
        AppErrorCode.INVALID_ROW_SPAN => UiMessages.InvalidRowSpan,
        AppErrorCode.INVALID_WEEK_HEADER => UiMessages.InvalidWeekHeader,
        AppErrorCode.INVALID_WEEKDAY_ORDER => UiMessages.InvalidWeekdayOrder,
        AppErrorCode.INVALID_HEADER_DATE when error.Parameters is [var value] =>
            string.Format(UiMessages.InvalidHeaderDate, value),
        AppErrorCode.WEEKDAY_MISMATCH when error.Parameters is [var value] =>
            string.Format(UiMessages.WeekdayMismatch, value),
        AppErrorCode.MISSING_WEEK_DATES => UiMessages.MissingWeekDates,
        AppErrorCode.INVALID_DATE_ORDER => UiMessages.InvalidDateOrder,
        AppErrorCode.TIME_RANGE_MISSING => UiMessages.TimeRangeMissing,
        AppErrorCode.WEEK_HEADER_MISSING => UiMessages.WeekHeaderMissing,
        AppErrorCode.SPAN_CROSSES_WEEKS => UiMessages.SpanCrossesWeeks,
        AppErrorCode.WEEK_DATES_REQUIRED => UiMessages.WeekDatesRequired,
        AppErrorCode.WEEK_NUMBER_MISSING => UiMessages.WeekNumberMissing,
        AppErrorCode.INVALID_LESSON_END => UiMessages.InvalidLessonEnd,
        AppErrorCode.INCOMPLETE_ROW => UiMessages.IncompleteRow,
        AppErrorCode.UNSUPPORTED_COLUMN_SPAN => UiMessages.UnsupportedColumnSpan,
        AppErrorCode.EXTRA_CELLS => UiMessages.ExtraCells,
        AppErrorCode.INCOMPLETE_TABLE => UiMessages.IncompleteTable,
        AppErrorCode.INVALID_SPAN when error.Parameters is [var value] =>
            string.Format(UiMessages.InvalidSpan, value),
        AppErrorCode.INVALID_TIME => UiMessages.InvalidTime,
        AppErrorCode.SCHEDULE_TYPE_CHANGED => UiMessages.ScheduleTypeChanged,
        AppErrorCode.NO_ROLE_SCHEDULES when error.Parameters is [var value] =>
            string.Format(UiMessages.NoRoleSchedules, value),
        AppErrorCode.TARGET_NOT_FOUND when error.Parameters is [string type, string target] =>
            string.Format(UiMessages.TargetNotFound, type, target),
        AppErrorCode.AMBIGUOUS_TARGET when error.Parameters is [var value] =>
            string.Format(UiMessages.AmbiguousTarget, value),
        AppErrorCode.OBJECT_LIST_MISSING when error.Parameters is [bool teacher] =>
            string.Format(UiMessages.ObjectListMissing, Role(teacher)),
        AppErrorCode.SITE_VALUE_REJECTED when error.Parameters is [ScheduleSiteField field, string label] =>
            string.Format(UiMessages.SiteValueRejected, Field(field), label),
        AppErrorCode.SITE_OPTIONS_MISSING when error.Parameters is [ScheduleSiteField field] =>
            string.Format(UiMessages.SiteOptionsMissing, Field(field)),
        AppErrorCode.SITE_CHOICE_REJECTED when error.Parameters is [ScheduleSiteField field, string label] =>
            string.Format(UiMessages.SiteChoiceRejected, Field(field), label),
        AppErrorCode.SITE_FORM_MISSING => UiMessages.SiteFormMissing,
        AppErrorCode.DATABASE_RESOURCE_MISSING when error.Parameters is [var value] =>
            string.Format(UiMessages.DatabaseResourceMissing, value),
        AppErrorCode.NEW_DATABASE_REQUIRED => UiMessages.NewDatabaseRequired,
        AppErrorCode.SCHEMA_UPDATE_BUSY => UiMessages.SchemaUpdateBusy,
        AppErrorCode.SCHEMA_VERSION_MISSING => UiMessages.SchemaVersionMissing,
        AppErrorCode.FOREIGN_KEY_VIOLATION when error.Parameters is [var value] =>
            string.Format(UiMessages.ForeignKeyViolation, value),
        AppErrorCode.UNKNOWN_EVENT_KIND when error.Parameters is [var value] =>
            string.Format(UiMessages.UnknownEventKind, value),
        AppErrorCode.EDITOR_DATA_CHANGED => UiMessages.EditorDataChanged,
        AppErrorCode.LESSON_SCHEDULE_REQUIRED => UiMessages.LessonScheduleRequired,
        AppErrorCode.HISTORY_CHANGED => UiMessages.HistoryChanged,
        AppErrorCode.EMPTY_IMPORT => UiMessages.EmptyImport,
        AppErrorCode.DUPLICATE_IMPORT_PAGE => UiMessages.DuplicateImportPage,
        AppErrorCode.IMPORT_UNAVAILABLE => UiMessages.ImportUnavailable,
        AppErrorCode.SOURCE_DATA_MISSING => UiMessages.SourceDataMissing,
        AppErrorCode.IMPORT_HAS_NO_LESSONS => UiMessages.ImportHasNoLessons,
        AppErrorCode.PAGE_UNAVAILABLE => UiMessages.PageUnavailable,
        AppErrorCode.AUDIO_FILE_REQUIRED => UiMessages.AudioFileRequired,
        AppErrorCode.FULL_PATH_REQUIRED => UiMessages.FullPathRequired,
        AppErrorCode.UNSUPPORTED_EXTENSION => UiMessages.UnsupportedExtension,
        AppErrorCode.INVALID_AUDIO_CONTENT => UiMessages.InvalidAudioContent,
        AppErrorCode.AUDIO_SIZE_CHANGED => UiMessages.AudioSizeChanged,
        AppErrorCode.AUDIO_UNAVAILABLE => UiMessages.AudioUnavailable,
        AppErrorCode.UNSUPPORTED_AUDIO => UiMessages.UnsupportedAudio,
        AppErrorCode.CHOOSE_AUDIO_AGAIN => UiMessages.ChooseAudioAgain,
        AppErrorCode.TYPE_MATCH_COUNT when error.Parameters is [string type, int count, string[] labels] =>
            string.Format(UiMessages.TypeMatchCount, type, count, string.Join(", ", labels)),
        AppErrorCode.ROLE_MATCH_COUNT when error.Parameters is [bool teacher, int count, string[] labels] =>
            string.Format(UiMessages.RoleMatchCount, Role(teacher), count, string.Join(", ", labels)),
        AppErrorCode.TABLE_MISSING => UiMessages.TableMissing,
        AppErrorCode.TABLE_FORMAT when error.Parameters is [AppError cause] =>
            string.Format(UiMessages.TableFormat, Describe(cause)),
        AppErrorCode.TABLE_FORMAT => string.Format(UiMessages.TableFormat, UiMessages.OperationFailed),
        AppErrorCode.GUIDE_SECTION_EXPECTED when error.Parameters is [int line] =>
            string.Format(UiMessages.GuideSectionExpected, line),
        AppErrorCode.GUIDE_HEADING_LEVEL_SKIPPED when error.Parameters is [int line] =>
            string.Format(UiMessages.GuideHeadingLevelSkipped, line),
        AppErrorCode.GUIDE_HEADING_EMPTY when error.Parameters is [int line] =>
            string.Format(UiMessages.GuideHeadingEmpty, line),
        AppErrorCode.GUIDE_SECTIONS_MISSING => UiMessages.GuideSectionsMissing,
        _ => UiMessages.OperationFailed
    };

    private static string Role(bool teacher) => teacher ? UiMessages.TeacherModeName : UiMessages.GroupModeName;

    private static string Field(ScheduleSiteField field) => field switch
    {
        ScheduleSiteField.TYPE => UiMessages.SiteFieldType,
        ScheduleSiteField.ROLE => UiMessages.SiteFieldRole,
        ScheduleSiteField.FACULTY => UiMessages.SiteFieldFaculty,
        ScheduleSiteField.COURSE => UiMessages.SiteFieldCourse,
        ScheduleSiteField.OBJECT => UiMessages.SiteFieldObject,
        ScheduleSiteField.SUBGROUP => UiMessages.SiteFieldSubgroup,
        _ => UiMessages.SiteFieldOther
    };
}
