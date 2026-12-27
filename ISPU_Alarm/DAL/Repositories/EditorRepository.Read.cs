using System.Globalization;
using ISPU_Alarm.AppCore.DomainModel;
using ISPU_Alarm.AppCore.Enums;
using ISPU_Alarm.AppCore.Helpers;
using ISPU_Alarm.AppCore.Interfaces.DTO;
using Microsoft.Data.Sqlite;

namespace ISPU_Alarm.DAL.Repositories;

internal sealed partial class EditorRepository
{
    private static readonly CultureInfo Culture = CultureInfo.InvariantCulture;
    private static string? Iso(DateOnly? date) => date?.ToString("yyyy-MM-dd", Culture);
    private static string? Stamp(DateTime? date) => date?.ToString("yyyy-MM-dd HH:mm:ss", Culture);

    private List<T> Query<T>(string sql, Func<SqliteDataReader, T> project, params object?[] args)
    {
        using var command = Command(sql, args);
        using var reader = command.ExecuteReader();
        var result = new List<T>();
        while (reader.Read()) result.Add(project(reader));
        return result;
    }

    private static int? Number(SqliteDataReader r, int i) => r.IsDBNull(i) ? null : r.GetInt32(i);
    private static string? Text(SqliteDataReader r, int i) => r.IsDBNull(i) ? null : r.GetString(i);
    private static DateOnly? Date(SqliteDataReader r, int i) =>
        r.IsDBNull(i) ? null : DateOnly.ParseExact(r.GetString(i), "yyyy-MM-dd", Culture);
    private static DateTime? Moment(SqliteDataReader r, int i) =>
        r.IsDBNull(i) ? null : DateTime.Parse(r.GetString(i), Culture);
    private static int[] Members(SqliteDataReader r, int i) =>
        r.IsDBNull(i) ? [] : r.GetString(i).Split(',').Select(v => int.Parse(v, Culture)).ToArray();

    public List<EditorEventDto> Events() => Query("""
        select e.id,e.kind,e.title,e.description,e.enabled,
            t.event_id,t.one_time_start,t.one_time_end,t.rec_frequency,t.rec_interval,
            t.rec_start_date,t.rec_until_date,t.days_of_week,t.rec_start_time,t.rec_end_time,t.end_day_offset,t.time_zone,
            a.mode,a.semester_id,a.use_questionnaire,a.days_of_week,a.from_date,a.through_date,a.anchor_event_id,
            a.offset_minutes,a.game_enabled,a.sound_enabled,a.melody_id,a.vibration_enabled,a.repeat_enabled,
            a.repeat_interval_seconds,a.repeat_max_count,a.snooze_seconds,a.flashlight_blink,a.lost_anchor,
            l.timeslot_id,l.week_day_id,l.week_number,l.lesson_type_id,l.subject_id,l.note,
            (select group_concat(academic_unit_id) from LessonAcademicUnit where lesson_id=e.id),
            (select group_concat(teacher_id) from LessonTeacher where lesson_id=e.id),
            (select group_concat(classroom_id) from LessonClassroom where lesson_id=e.id),
            h.semester_id,h.schedule_type_id,sl.occurrence_date,h.source,l.is_partial,
            h.start_date,h.end_date,h.first_academic_week,sl.starts_at,sl.continuation
        from UserEvent e left join EventTiming t on t.event_id=e.id left join Alarm a on a.id=e.id
        left join Lesson l on l.id=e.id
        left join ScheduleLesson sl on sl.id=(select min(id) from ScheduleLesson where lesson_id=l.id)
        left join Schedule h on h.id=sl.schedule_id
        where not exists(select 1 from LessonOverride o where o.lesson_id=e.id)
        order by e.id desc
        """, ReadEvent);

    private static EditorEventDto ReadEvent(SqliteDataReader r)
    {
        int id = r.GetInt32(0);
        var item = new UserEventDto
        {
            Id = id,
            Kind = Enum.Parse<EventKind>(r.GetString(1), true),
            Title = r.GetString(2),
            Description = Text(r, 3),
            Enabled = r.GetBoolean(4)
        };
        var timing = r.IsDBNull(5) ? null : new EventTimingDto
        {
            EventId = id,
            OneTimeStart = Moment(r, 6),
            OneTimeEnd = Moment(r, 7),
            Frequency = Text(r, 8),
            Interval = Number(r, 9),
            StartDate = Date(r, 10),
            UntilDate = Date(r, 11),
            DaysOfWeek = Number(r, 12),
            StartMinutes = Number(r, 13),
            EndMinutes = Number(r, 14),
            EndDayOffset = Number(r, 15),
            TimeZone = r.GetString(16)
        };
        var alarm = r.IsDBNull(17) ? null : new AlarmDto
        {
            Id = id,
            Mode = AlarmModeCodes.Parse(r.GetString(17)) ?? throw new InvalidDataException(),
            SemesterId = Number(r, 18),
            UseQuestionnaire = r.GetBoolean(19),
            DaysOfWeek = Number(r, 20),
            FromDate = Date(r, 21),
            ThroughDate = Date(r, 22),
            AnchorEventId = Number(r, 23),
            OffsetMinutes = r.GetInt32(24),
            GameEnabled = r.GetBoolean(25),
            SoundEnabled = r.GetBoolean(26),
            MelodyId = Number(r, 27),
            VibrationEnabled = r.GetBoolean(28),
            RepeatEnabled = r.GetBoolean(29),
            RepeatIntervalSeconds = Number(r, 30),
            RepeatMaxCount = Number(r, 31),
            SnoozeSeconds = Number(r, 32),
            FlashlightBlink = r.GetBoolean(33),
            LostAnchor = r.GetBoolean(34)
        };
        var lesson = r.IsDBNull(35) ? null : new LessonDto
        {
            Id = id,
            TimeslotId = r.GetInt16(35),
            WeekDayId = r.GetInt16(36),
            WeekNumber = r.GetInt16(37),
            LessonTypeId = r.IsDBNull(38) ? null : r.GetInt16(38),
            SubjectId = Number(r, 39),
            Note = Text(r, 40),
            AcademicUnitIds = Members(r, 41),
            TeacherIds = Members(r, 42),
            ClassroomIds = Members(r, 43),
            SemesterId = Number(r, 44),
            ScheduleTypeId = Number(r, 45),
            OccurrenceDate = Date(r, 46),
            Source = Text(r, 47) ?? "editor",
            IsPartial = r.GetBoolean(48)
        };
        return new(item, timing, alarm, lesson, Date(r, 49), Date(r, 50), Number(r, 51), Number(r, 52),
            !r.IsDBNull(53) && r.GetBoolean(53));
    }

    public QuestionnaireDto? Profile() => Query("""
        select id,gender,role,academic_unit_id,teacher_id,travel_minutes,get_ready_minutes,
            extra_before_lesson_minutes,homework_interval_minutes,sleep_minutes,wake_up_time,start_homework_time
        from Questionnaire where id=1
        """, r => new QuestionnaireDto
        {
            Id = r.GetInt32(0), IsSaved = true, Gender = Text(r, 1), Role = r.GetString(2),
            AcademicUnitId = Number(r, 3), TeacherId = Number(r, 4), TravelMinutes = r.GetInt16(5),
            GetReadyMinutes = r.GetInt16(6), ExtraBeforeLessonMinutes = r.GetInt16(7),
            HomeworkIntervalMinutes = r.GetInt16(8), SleepMinutes = r.GetInt16(9),
            WakeUpTime = TimeSpan.FromMinutes(r.GetInt32(10)), StartHomeworkTime = TimeSpan.FromMinutes(r.GetInt32(11))
        }).SingleOrDefault();

    public List<Semester> Semesters() =>
        Query("select id,start_year,term from Semester order by start_year desc,term desc",
            r => new Semester { Id = r.GetInt32(0), StartYear = r.GetInt32(1), Term = r.GetInt32(2) });

    public List<EditorScheduleTypeDto> Categories() =>
        Query("select id,source_label from ScheduleType order by category='постоянное' desc,id",
            r => new EditorScheduleTypeDto(r.GetInt32(0), r.GetString(1)));

    public List<string> Games() => Query("select name from Game where enabled=1", r => r.GetString(0));

    public List<MelodyDto> Melodies() => Query("""
        select id,title,file_name,path,(select count(*) from Alarm where melody_id=m.id) from Melody m order by title,id
        """, r => new MelodyDto
        {
            Id = r.GetInt32(0),
            Title = r.GetString(1),
            FileName = r.GetString(2),
            Path = r.GetString(3),
            Uses = r.GetInt32(4)
        });

    public List<AcademicUnitDto> Units() =>
        Query("select id,study_year,name,sub_number,full_name from AcademicUnit order by full_name",
            r => new AcademicUnitDto { Id = r.GetInt32(0), StudyYear = r.GetInt16(1), Name = r.GetString(2),
                SubNumber = Text(r, 3), FullName = r.GetString(4) });

    public List<TeacherDto> Teachers() => Query("select id,name from Teacher order by name,id",
        r => new TeacherDto { Id = r.GetInt32(0), Name = r.GetString(1) });

    public List<ClassroomDto> Rooms() => Query("select id,name from Classroom order by name",
        r => new ClassroomDto { Id = r.GetInt32(0), Name = r.GetString(1) });

    public List<SubjectDto> Subjects() => Query("select id,name from Subject order by name",
        r => new SubjectDto { Id = r.GetInt32(0), Name = r.GetString(1) });

    public List<TimeslotDto> Timeslots() => Query("select id,start_time,end_time from Timeslot order by id",
        r => new TimeslotDto { Id = r.GetInt16(0), StartTime = TimeSpan.Parse(r.GetString(1), Culture),
            EndTime = TimeSpan.Parse(r.GetString(2), Culture) });

    public List<WeekDayDto> WeekDays() => Query("select id,short_name,name from WeekDay order by id",
        r => new WeekDayDto { Id = r.GetInt16(0), ShortName = r.GetString(1), Name = r.GetString(2) });

    public List<LessonTypeDto> LessonTypes() => Query("select id,name from LessonType order by id",
        r => new LessonTypeDto { Id = r.GetInt16(0), Name = r.GetString(1), NormalizedType = LessonTypeNormalizer.Parse(r.GetString(1)) });

    public List<SleepRecordDto> SleepRecords() =>
        Query("select id,sleep_date,started_at,finished_at,duration_minutes,session_id from SleepRecord order by sleep_date desc,id desc",
            r => new SleepRecordDto
            {
                Id = r.GetInt32(0),
                Day = Date(r, 1)!.Value,
                StartedAt = Moment(r, 2),
                FinishedAt = Moment(r, 3),
                DurationMinutes = r.GetInt32(4),
                SessionId = Number(r, 5)
            });

    public List<HomeworkRecordDto> HomeworkRecords() =>
        Query("select id,homework_date,started_at,finished_at,duration_minutes,session_id from HomeworkRecord order by homework_date desc,id desc",
            r => new HomeworkRecordDto
            {
                Id = r.GetInt32(0),
                Day = Date(r, 1)!.Value,
                StartedAt = Moment(r, 2),
                FinishedAt = Moment(r, 3),
                DurationMinutes = r.GetInt32(4),
                SessionId = Number(r, 5)
            });

    public List<EditorGameDto> GameRecords() => Query("""
        select g.id,n.name,a.game_record_id is not null,g.outcome,g.started_at,g.finished_at,g.score
        from AllGameRecord g join Game n on n.id=g.game_id left join AlarmGameRecord a on a.game_record_id=g.id
        order by g.started_at desc
        """, r => new EditorGameDto(r.GetInt32(0), r.GetString(1), r.GetBoolean(2), r.GetString(3),
            r.GetDateTime(4), Moment(r, 5), r.IsDBNull(6) ? null : r.GetInt64(6)));

    public List<EditorHistoryDto> Downloads() => Query("""
        select h.id,h.semester_id,t.source_label,h.target,h.requested_role,h.fetched_at,h.status,h.is_active,
            h.study_year,h.lesson_count,h.full_count,h.partial_count,h.page_count,h.error,h.source_url
        from ScheduleHistory h left join ScheduleType t on t.id=h.schedule_type_id order by h.fetched_at desc
        """, r => new EditorHistoryDto(new ScheduleHistoryDto
        {
            Id = r.GetInt32(0), SemesterId = Number(r, 1), ScheduleType = Text(r, 2), Target = Text(r, 3),
            Role = Text(r, 4), FetchedAt = r.GetDateTime(5), Status = r.GetString(6), IsActive = r.GetBoolean(7),
            StudyYear = Number(r, 8), LessonCount = r.GetInt32(9), FullCount = r.GetInt32(10),
            PartialCount = r.GetInt32(11), PageCount = r.GetInt32(12), Error = Text(r, 13)
        }, r.GetString(14)));

    public List<EventPauseDto> Pauses() =>
        Query("select event_id,from_date,through_date from EventPause where scope='event'",
            r => new EventPauseDto
            {
                EventId = r.GetInt32(0),
                FromDate = Date(r, 1)!.Value,
                ThroughDate = Date(r, 2)!.Value
            });

    public List<EventExceptionDto> Exceptions() =>
        Query("select event_id,original_start,replacement_event_id from EventException",
            r => new EventExceptionDto
            {
                EventId = r.GetInt32(0),
                OriginalStart = r.GetDateTime(1),
                ReplacementEventId = Number(r, 2)
            });

    public List<EditorDraftDto> Drafts() => Query("select action,entity,mode,state_json from EditorDraft",
        r => new EditorDraftDto(int.TryParse(r.GetString(0), out int action) ? action : -1,
            r.GetString(1), r.GetString(2), r.GetString(3)));

    public EditorSelectionDto? State() => Query("select action,entity from EditorState",
        r => new EditorSelectionDto(int.TryParse(r.GetString(0), out int action) ? action : -1, r.GetString(1))).SingleOrDefault();

    public List<int> Replacements(int id) =>
        Query("select replacement_event_id from EventException where event_id=$0 and action='replace'", r => r.GetInt32(0), id);

    public List<LessonOwnerDto> Owners(int id) => Query("select academic_unit_id,teacher_id from LessonOwner where lesson_id=$0",
        r => new LessonOwnerDto(Number(r, 0), Number(r, 1)), id);
}
