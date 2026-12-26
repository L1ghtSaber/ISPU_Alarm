create table AcademicUnit
(
    id         integer primary key autoincrement,
    study_year integer not null check (study_year between 1 and 5),
    name       text    not null check (trim(name) <> ''),
    sub_number text check (sub_number is null or trim(sub_number) <> ''),
    full_name  text    not null unique check (trim(full_name) <> '')
) strict;

create table Teacher
(
    id   integer primary key autoincrement,
    name text not null check (trim(name) <> '')
);

create table Subject
(
    id   integer primary key autoincrement,
    name text unique not null check (trim(name) <> '')
);

create table LessonType
(
    id   integer primary key check (id between 1 and 32),
    name text unique not null check (trim(name) <> '')
);

create table Classroom
(
    id   integer primary key autoincrement,
    name text unique not null check (trim(name) <> '')
);

create table WeekDay
(
    id         integer primary key check (id between 1 and 7),
    short_name text unique not null check (trim(short_name) <> ''),
    name       text unique not null check (trim(name) <> '')
);

create table Timeslot
(
    id         integer primary key check (id between 1 and 7),
    start_time text not null,
    end_time   text not null
);

create table UserSettings
(
    id                    integer primary key default 1 check (id = 1),
    theme_color           text,
    button_sounds_enabled integer not null    default 1 check (button_sounds_enabled in (0, 1)),
    font_family           text,
    notifications_enabled integer not null    default 1 check (notifications_enabled in (0, 1)),
    updated_at            text    not null    default current_timestamp
);

create table Game
(
    id         integer primary key autoincrement,
    name       text    not null unique,
    result_type text not null default 'points' check (result_type in ('points', 'time')),
    higher_is_better integer not null default 1 check (higher_is_better in (0, 1)),
    enabled    integer not null default 1 check (enabled in (0, 1)),
    updated_at text    not null default current_timestamp
);

create table Questionnaire
(
    id                          integer primary key check (id = 1),
    gender                      text check (gender in ('male', 'female')),
    role                        text    not null check (role in ('student', 'teacher')),
    academic_unit_id            integer references AcademicUnit (id) on delete restrict,
    teacher_id                  integer references Teacher (id) on delete restrict,
    travel_minutes              integer not null check (travel_minutes between 0 and 1440),
    get_ready_minutes           integer not null check (get_ready_minutes between 0 and 1440),
    extra_before_lesson_minutes integer not null check (extra_before_lesson_minutes between 0 and 1440),
    homework_interval_minutes   integer not null check (homework_interval_minutes between 0 and 1440),
    sleep_minutes               integer not null check (sleep_minutes between 0 and 1440),
    wake_up_time                integer not null check (wake_up_time between 0 and 1439),
    start_homework_time         integer not null check (start_homework_time between 0 and 1439),
    updated_at                  text    not null default current_timestamp,
    check ((role = 'student' and teacher_id is null) or (role = 'teacher' and academic_unit_id is null))
) strict;

create table Semester
(
    id         integer primary key,
    start_year integer not null check (start_year between 1900 and 9998),
    term       integer not null check (term in (1, 2)),
    unique (start_year, term)
) strict;

create table ScheduleViewState
(
    id                    integer primary key check (id = 1) references Questionnaire (id) on delete cascade,
    last_academic_unit_id integer references AcademicUnit (id) on delete set null,
    last_teacher_id       integer references Teacher (id) on delete set null,
    semester_id           integer references Semester (id) on delete set null
);

create table UserEvent
(
    id          integer primary key autoincrement,
    kind        text    not null default 'lesson' check (kind in ('lesson', 'personal', 'alarm')),
    title       text    not null check (kind = 'lesson' or trim(title) <> ''),
    description text,
    enabled     integer not null default 1 check (enabled in (0, 1)),
    created_at  text    not null default current_timestamp,
    updated_at  text    not null default current_timestamp
);

create table Lesson
(
    id             integer primary key references UserEvent (id) on delete cascade,
    timeslot_id    integer not null references Timeslot (id),
    week_day_id    integer not null references WeekDay (id),
    week_number    integer not null check (week_number in (1, 2)),
    lesson_type_id integer references LessonType (id),
    subject_id     integer references Subject (id) on delete set null,
    note           text,
    is_partial     integer not null default 0 check (is_partial in (0, 1)),
    source_text    text,
    check (is_partial = 0 or length(trim(coalesce(source_text, ''))) > 0)
);

create table LessonAcademicUnit
(
    lesson_id        integer not null references Lesson (id) on delete cascade,
    academic_unit_id integer not null references AcademicUnit (id) on delete cascade,
    primary key (lesson_id, academic_unit_id)
);

create table LessonTeacher
(
    lesson_id  integer not null references Lesson (id) on delete cascade,
    teacher_id integer not null references Teacher (id) on delete cascade,
    primary key (lesson_id, teacher_id)
);

create table LessonClassroom
(
    lesson_id    integer not null references Lesson (id) on delete cascade,
    classroom_id integer not null references Classroom (id) on delete cascade,
    primary key (lesson_id, classroom_id)
);

create table Melody
(
    id        integer primary key autoincrement,
    title     text not null check (trim(title) <> ''),
    file_name text not null check (trim(file_name) <> ''),
    path      text not null unique check (trim(path) <> '')
) strict;

create table Alarm
(
    id                      integer primary key references UserEvent (id) on delete cascade,
    mode                    text    not null check (mode in ('standalone', 'event', 'first_lesson', 'wake_up', 'homework')),
    semester_id             integer references Semester (id) on delete restrict,
    use_questionnaire       integer not null default 0 check (use_questionnaire in (0, 1)),
    days_of_week            integer check (days_of_week between 1 and 127),
    from_date               text check (from_date is null or date(from_date, '+0 days') is from_date),
    through_date            text check (through_date is null or date(through_date, '+0 days') is through_date),
    anchor_event_id         integer references UserEvent (id) on delete set null,
    lost_anchor             integer not null default 0 check (lost_anchor in (0, 1)),
    offset_minutes          integer not null default 0,
    game_enabled            integer not null default 0 check (game_enabled in (0, 1)),
    sound_enabled           integer not null default 1 check (sound_enabled in (0, 1)),
    melody_id               integer references Melody (id) on delete set null,
    vibration_enabled       integer not null default 1 check (vibration_enabled in (0, 1)),
    repeat_enabled          integer not null default 0 check (repeat_enabled in (0, 1)),
    repeat_interval_seconds integer check (repeat_interval_seconds > 0),
    repeat_max_count        integer check (repeat_max_count > 0),
    snooze_seconds          integer check (snooze_seconds > 0),
    flashlight_blink        integer not null default 0 check (flashlight_blink in (0, 1)),
    check ((mode = 'event') = (anchor_event_id is not null or lost_anchor = 1)),
    check (lost_anchor = 0 or anchor_event_id is null),
    check (mode <> 'standalone' or (offset_minutes = 0 and days_of_week is null
        and from_date is null and through_date is null)),
    check ((mode = 'first_lesson') = (semester_id is not null)),
    check (use_questionnaire = 0 or (mode = 'first_lesson' and offset_minutes = 0)),
    check (through_date >= from_date),
    check (anchor_event_id is null or anchor_event_id <> id),
    check (repeat_enabled = 0 or (repeat_interval_seconds is not null and repeat_max_count is not null))
) strict;

create table EventTiming
(
    event_id       integer primary key references UserEvent (id) on delete cascade,
    time_zone      text    not null default 'local' check (trim(time_zone) <> ''),
    is_recurring   integer not null default 0 check (is_recurring in (0, 1)),
    one_time_start text check (one_time_start is null or datetime(one_time_start, '+0 seconds') is one_time_start),
    one_time_end   text check (one_time_end is null or datetime(one_time_end, '+0 seconds') is one_time_end),
    rec_frequency  text check (rec_frequency in ('daily', 'weekly', 'monthly', 'yearly')),
    rec_interval   integer check (rec_interval >= 1),
    rec_start_date text check (rec_start_date is null or date(rec_start_date, '+0 days') is rec_start_date),
    rec_until_date text check (rec_until_date is null or date(rec_until_date, '+0 days') is rec_until_date),
    days_of_week   integer check (days_of_week between 1 and 127),
    rec_start_time integer check (rec_start_time between 0 and 1439),
    rec_end_time   integer check (rec_end_time between 0 and 1439),
    end_day_offset integer check (end_day_offset in (0, 1)),
    check ((is_recurring = 0 and one_time_start is not null and rec_frequency is null
        and rec_interval is null and rec_start_date is null and rec_until_date is null
        and days_of_week is null and rec_start_time is null and rec_end_time is null and end_day_offset is null)
        or (is_recurring = 1 and one_time_start is null and one_time_end is null
            and rec_frequency is not null and rec_interval is not null and rec_start_date is not null
            and rec_start_time is not null and (rec_frequency = 'weekly') = (days_of_week is not null))),
    check (one_time_end is null or (one_time_end > one_time_start and unixepoch(one_time_end) - unixepoch(one_time_start) <= 86400)),
    check (rec_until_date is null or rec_until_date >= rec_start_date),
    check ((rec_end_time is null) = (end_day_offset is null)),
    check (rec_end_time is null or rec_end_time + 1440 * end_day_offset - rec_start_time between 1 and 1440)
) strict;

create table EventPause
(
    id           integer primary key,
    scope        text not null check (scope in ('event', 'all_alarms')),
    event_id     integer references UserEvent (id) on delete cascade,
    from_date    text not null check (from_date is null or date(from_date, '+0 days') is from_date),
    through_date text not null check (through_date is null or date(through_date, '+0 days') is through_date),
    check ((scope = 'event') = (event_id is not null)),
    check (through_date >= from_date)
);

create table EventException
(
    event_id             integer not null references UserEvent (id) on delete cascade,
    original_start       text    not null check (original_start is null or
                                                 datetime(original_start, '+0 seconds') is original_start),
    action               text    not null check (action in ('skip', 'replace')),
    replacement_event_id integer unique references UserEvent (id) on delete cascade,
    primary key (event_id, original_start),
    check ((action = 'replace') = (replacement_event_id is not null)),
    check (replacement_event_id <> event_id)
);

create table LessonOverride
(
    lesson_id            integer primary key references Lesson (id) on delete cascade,
    hidden               integer not null check (hidden in (0, 1)),
    replacement_event_id integer unique references Lesson (id) on delete cascade,
    check ((hidden = 1) = (replacement_event_id is null)),
    check (replacement_event_id <> lesson_id)
);

create table AlarmSession
(
    id             integer primary key,
    alarm_id       integer references Alarm (id) on delete set null,
    alarm_title    text    not null,
    scheduled_at   text    not null check (scheduled_at is null or
                                           datetime(scheduled_at, '+0 seconds') is scheduled_at),
    first_fired_at text check (first_fired_at is null or datetime(first_fired_at, '+0 seconds') is first_fired_at),
    finished_at    text check (finished_at is null or datetime(finished_at, '+0 seconds') is finished_at),
    outcome        text    not null default 'pending' check (outcome in ('pending', 'ringing', 'dismissed', 'missed', 'cancelled')),
    unique (alarm_id, scheduled_at),
    check (finished_at is null or first_fired_at is null or finished_at >= first_fired_at),
    check (outcome not in ('ringing', 'dismissed') or first_fired_at is not null),
    check (outcome not in ('dismissed', 'missed', 'cancelled') or finished_at is not null)
);

create table AlarmAction
(
    id          integer primary key,
    session_id  integer not null references AlarmSession (id) on delete cascade,
    sequence_no integer not null check (sequence_no > 0),
    action      text    not null check (action in ('first', 'repeat', 'snooze', 'resume', 'attempt', 'dismiss')),
    started_at  text check (started_at is null or datetime(started_at, '+0 seconds') is started_at),
    occurred_at text    not null check (occurred_at is null or datetime(occurred_at, '+0 seconds') is occurred_at),
    result      text,
    unique (session_id, sequence_no),
    check (started_at is null or occurred_at >= started_at),
    check (action <> 'attempt' or (started_at is not null and result is not null))
);

create table SleepRecord
(
    id               integer primary key,
    session_id       integer unique references AlarmSession (id) on delete set null,
    sleep_date       text    not null check (date(sleep_date, '+0 days') is sleep_date),
    started_at       text check (started_at is null or
                                 datetime(started_at, '+0 seconds') is started_at),
    finished_at      text check (finished_at is null or
                                 datetime(finished_at, '+0 seconds') is finished_at),
    duration_minutes integer not null check (duration_minutes between 0 and 1440),
    created_at       text    not null default current_timestamp,
    updated_at       text    not null default current_timestamp,

    check ((started_at is null) = (finished_at is null)),

    check (finished_at is null or finished_at > started_at),

    check (finished_at is null or
           unixepoch(finished_at) - unixepoch(started_at) = duration_minutes * 60),

    check (finished_at is null or sleep_date = date(finished_at))
) strict;

create table HomeworkRecord
(
    id               integer primary key,
    session_id       integer unique references AlarmSession (id) on delete set null,
    homework_date    text    not null check (date(homework_date, '+0 days') is homework_date),
    started_at       text check (started_at is null or
                                 datetime(started_at, '+0 seconds') is started_at),
    finished_at      text check (finished_at is null or
                                 datetime(finished_at, '+0 seconds') is finished_at),
    duration_minutes integer not null check (duration_minutes between 0 and 1440),
    created_at       text    not null default current_timestamp,
    updated_at       text    not null default current_timestamp,

    check ((started_at is null) = (finished_at is null)),

    check (finished_at is null or finished_at > started_at),

    check (finished_at is null or
           unixepoch(finished_at) - unixepoch(started_at) = duration_minutes * 60),

    check (started_at is null or homework_date = date(started_at))
) strict;

create table AllGameRecord
(
    id          integer primary key,
    game_id     integer not null references Game (id) on delete restrict,
    started_at  text    not null check (started_at is null or datetime(started_at, '+0 seconds') is started_at),
    finished_at text check (finished_at is null or datetime(finished_at, '+0 seconds') is finished_at),
    score       integer check (score is null or typeof(score) = 'integer'),
    outcome     text    not null default 'running' check (outcome in ('running', 'won', 'lost', 'aborted')),
    check (finished_at is null or finished_at >= started_at),
    check ((outcome = 'running') = (finished_at is null))
);

create table AlarmGameRecord
(
    game_record_id  integer primary key references AllGameRecord (id) on delete cascade,
    alarm_action_id integer not null references AlarmAction (id) on delete restrict
);

create table ScheduleType
(
    id           integer primary key,
    category     text not null check (trim(category) <> ''),
    source_label text not null unique check (trim(source_label) <> '')
);

create table Schedule
(
    id                  integer primary key,
    semester_id         integer not null references Semester (id),
    source              text    not null,
    schedule_type_id    integer not null references ScheduleType (id),
    academic_unit_id    integer references AcademicUnit (id) on delete cascade,
    teacher_id          integer references Teacher (id) on delete cascade,
    start_date          text check (start_date is null or date(start_date, '+0 days') is start_date),
    end_date            text check (end_date is null or date(end_date, '+0 days') is end_date),
    first_academic_week integer check (first_academic_week in (1, 2)),
    source_header       text,
    selection_json      text not null default '{}' check (json_valid(selection_json)),
    check ((academic_unit_id is null) <> (teacher_id is null)),
    check (start_date is null or end_date is null or end_date >= start_date)
);

create table RAW_ScheduleImport
(
    id               integer primary key autoincrement,
    source_url       text    not null,
    semester_id      integer references Semester (id),
    schedule_type_id integer references ScheduleType (id),
    requested_role   text check (requested_role in ('student', 'teacher')),
    target           text,
    study_year       integer check (study_year between 1 and 5),
    fetched_at       text    not null default current_timestamp,
    status           text    not null check (status in ('pending', 'ok', 'partial', 'failed', 'cancelled', 'empty')),
    parser_version   text    not null,
    accepted_partial integer not null default 0 check (accepted_partial in (0, 1)),
    error            text,
    check (accepted_partial = 0 or status = 'partial'),
    check ((semester_id is not null and requested_role is not null)
        or (semester_id is null and requested_role is null and schedule_type_id is null))
);

create table SchedulePageSource
(
    id             integer primary key,
    import_id      integer not null references RAW_ScheduleImport (id) on delete cascade,
    schedule_id    integer references Schedule (id) on delete set null,
    page_key       text    not null check (trim(page_key) <> ''),
    selection_json text    not null check (json_valid(selection_json)),
    status         text    not null check (status in ('ok', 'partial', 'failed', 'empty')),
    is_active      integer not null default 0 check (is_active in (0, 1)),
    error          text,
    unique (import_id, schedule_id, page_key),
    unique (id, import_id),
    check (is_active = 0 or schedule_id is not null),
    check (is_active = 0 or status in ('ok', 'partial'))
);

create table RAW_Lesson
(
    id           integer primary key autoincrement,
    import_id    integer not null references RAW_ScheduleImport (id) on delete cascade,
    page_id      integer,
    week_number  integer check (week_number in (1, 2)),
    week_day_id  integer references WeekDay (id),
    slot_number  integer check (slot_number > 0),
    lesson_date  text check (lesson_date is null or date(lesson_date, '+0 days') is lesson_date),
    starts_at    integer check (starts_at between 0 and 1439),
    ends_at      integer check (ends_at between 1 and 1440),
    row_span     integer not null default 1 check (row_span >= 1),
    part         integer not null default 0 check (part >= 0),
    raw_text     text    not null,
    parsed_json  text check (parsed_json is null or json_valid(parsed_json)),
    parse_status text    not null check (parse_status in ('ok', 'partial', 'failed')),
    parse_error  text,
    foreign key (page_id, import_id) references SchedulePageSource (id, import_id) on delete cascade,
    check (ends_at is null or starts_at is null or ends_at > starts_at)
);

create table ScheduleLesson
(
    id              integer primary key,
    schedule_id     integer not null references Schedule (id) on delete cascade,
    lesson_id       integer not null references Lesson (id) on delete cascade,
    raw_lesson_id   integer references RAW_Lesson (id) on delete set null,
    occurrence_date text check (occurrence_date is null or date(occurrence_date, '+0 days') is occurrence_date),
    starts_at       integer check (starts_at between 0 and 1439),
    ends_at         integer check (ends_at between 1 and 1440),
    row_span        integer not null default 1 check (row_span >= 1),
    continuation    integer not null default 0 check (continuation in (0, 1)),
    part            integer not null default 0 check (part >= 0),
    check ((starts_at is null) = (ends_at is null)),
    check (ends_at > starts_at)
) strict;

create table EditorState
(
    id     integer primary key check (id = 1),
    action text not null check (trim(action) <> ''),
    entity text not null check (trim(entity) <> ''),
    mode   text not null check (trim(mode) <> '')
) strict;

create table EditorDraft
(
    action     text not null check (trim(action) <> ''),
    entity     text not null check (trim(entity) <> ''),
    mode       text not null check (trim(mode) <> ''),
    state_json text not null check (json_valid(state_json) and json_type(state_json) = 'object'),
    updated_at text not null default current_timestamp,
    primary key (action, entity)
) strict;

-- представления
create view GameStatistics as
select g.id                                                     as game_id,
       g.name,
       g.enabled, g.result_type, g.higher_is_better,
       case when g.higher_is_better = 1
            then max(r.score) filter (where r.outcome in ('won', 'lost'))
            else min(r.score) filter (where r.outcome in ('won', 'lost')) end as best_score,
       count(r.id)                                              as plays,
       count(a.game_record_id)                                  as alarm_plays,
       count(r.id) - count(a.game_record_id)                    as free_plays,
       min(r.score) filter (where r.outcome in ('won', 'lost')) as min_score,
       max(r.score) filter (where r.outcome in ('won', 'lost')) as max_score
from Game g
         left join AllGameRecord r on r.game_id = g.id
         left join AlarmGameRecord a on a.game_record_id = r.id
group by g.id;

create view AlarmStatistics as
select s.id                                                   as session_id,
       count(a.id) filter (where a.action = 'repeat')         as repeats,
       count(a.id) filter (where a.action = 'attempt')        as attempts,
       count(a.id) filter (where a.action = 'snooze')         as snoozes,
       unixepoch(s.finished_at) - unixepoch(s.first_fired_at) as elapsed_seconds
from AlarmSession s
         left join AlarmAction a on a.session_id = s.id
group by s.id;

-- для выбранной подгруппы учитываем общую пару всей группы
create view UnitLesson as
select u.id as unit_id, l.lesson_id
from LessonAcademicUnit l
         join AcademicUnit u on u.id = l.academic_unit_id
where u.sub_number is not null
union
select u.id, l.lesson_id
from LessonAcademicUnit l
         join AcademicUnit g on g.id = l.academic_unit_id
         join AcademicUnit u on u.study_year = g.study_year and u.name = g.name
where g.sub_number is null
  and u.sub_number is not null;

create view ActiveScheduleLesson as
select s.semester_id, s.id as schedule_id, sl.lesson_id, sl.occurrence_date, sl.id as link_id,
       s.academic_unit_id, s.teacher_id, s.schedule_type_id, s.source
from Schedule s
         join ScheduleLesson sl on sl.schedule_id = s.id
where sl.occurrence_date is null or
      ((s.start_date is null or sl.occurrence_date >= s.start_date)
          and (s.end_date is null or sl.occurrence_date <= s.end_date));

create view ScheduleHistory as
select i.*, coalesce(p.pages, 0) as page_count, coalesce(p.active, 0) as is_active,
       coalesce(r.total, 0) as lesson_count, coalesce(r.full_count, 0) as full_count,
       coalesce(r.partial_count, 0) as partial_count
from RAW_ScheduleImport i
         left join (select import_id, count(*) as pages, max(is_active) as active
                    from SchedulePageSource group by import_id) p on p.import_id = i.id
         left join (select import_id, count(*) as total, sum(parse_status = 'ok') as full_count,
                           sum(parse_status = 'partial') as partial_count
                    from RAW_Lesson group by import_id) r on r.import_id = i.id;

create view PastSemester as
select id from Semester
where printf('%04d-%s', start_year + 1, case term when 1 then '02-01' else '07-01' end)
      <= date('now', 'localtime');

create table SubjectHistory
(
    semester_id integer not null references Semester (id) on delete cascade,
    subject_id integer not null references Subject (id) on delete cascade,
    name text not null,
    primary key (semester_id, subject_id)
) strict;

create table TeacherHistory
(
    semester_id integer not null references Semester (id) on delete cascade,
    teacher_id integer not null references Teacher (id) on delete cascade,
    name text not null,
    primary key (semester_id, teacher_id)
) strict;

create table ClassroomHistory
(
    semester_id integer not null references Semester (id) on delete cascade,
    classroom_id integer not null references Classroom (id) on delete cascade,
    name text not null,
    primary key (semester_id, classroom_id)
) strict;

create table AcademicUnitHistory
(
    semester_id integer not null references Semester (id) on delete cascade,
    academic_unit_id integer not null references AcademicUnit (id) on delete cascade,
    name text not null,
    primary key (semester_id, academic_unit_id)
) strict;

-- владельцы для добавления новых связей, чтение календаря использует только ScheduleLesson
create view LessonOwner as
select lesson_id, academic_unit_id, null as teacher_id from LessonAcademicUnit
union
select lesson_id, unit_id, null from UnitLesson
union all
select lesson_id, null, teacher_id from LessonTeacher;
