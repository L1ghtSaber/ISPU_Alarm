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
    name text not null
);

create table Subject
(
    id   integer primary key autoincrement,
    name text unique not null
);

create table LessonType
(
    id   integer primary key check (id between 1 and 16),
    name text unique not null
);

create table Classroom
(
    id   integer primary key autoincrement,
    name text unique not null
);

create table WeekDay
(
    id         integer primary key check (id between 1 and 7),
    short_name text unique not null,
    name       text unique not null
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
    enabled    integer not null default 1 check (enabled in (0, 1)),
    updated_at text    not null default current_timestamp
);

create table Questionnaire
(
    id                          integer primary key check (id = 1),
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
    title       text    not null,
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
    subject_id     integer references Subject (id),
    note           text,
    is_partial     integer not null default 0 check (is_partial in (0, 1)),
    source_text    text,
    check (is_partial = 0 or length(trim(coalesce(source_text, ''))) > 0)
);

create table LessonAcademicUnit
(
    lesson_id        integer not null references Lesson (id) on delete cascade,
    academic_unit_id integer not null references AcademicUnit (id) on delete restrict,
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

create table Alarm
(
    id                      integer primary key references UserEvent (id) on delete cascade,
    mode                    text    not null check (mode in ('standalone', 'event', 'first_lesson')),
    anchor_event_id         integer references UserEvent (id) on delete restrict,
    offset_minutes          integer not null default 0,
    game_enabled            integer not null default 0 check (game_enabled in (0, 1)),
    sound_enabled           integer not null default 1 check (sound_enabled in (0, 1)),
    melody                  text,
    vibration_enabled       integer not null default 1 check (vibration_enabled in (0, 1)),
    repeat_enabled          integer not null default 0 check (repeat_enabled in (0, 1)),
    repeat_interval_seconds integer check (repeat_interval_seconds > 0),
    repeat_max_count        integer check (repeat_max_count > 0),
    snooze_seconds          integer check (snooze_seconds > 0),
    flashlight_blink        integer not null default 0 check (flashlight_blink in (0, 1)),
    check ((mode = 'event') = (anchor_event_id is not null)),
    check (mode <> 'standalone' or offset_minutes = 0),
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
    end_day_offset integer check (end_day_offset >= 0),
    check ((is_recurring = 0 and one_time_start is not null and rec_frequency is null
        and rec_interval is null and rec_start_date is null and rec_until_date is null
        and days_of_week is null and rec_start_time is null and rec_end_time is null and end_day_offset is null)
        or (is_recurring = 1 and one_time_start is null and one_time_end is null
            and rec_frequency is not null and rec_interval is not null and rec_start_date is not null
            and rec_start_time is not null and (rec_frequency = 'weekly') = (days_of_week is not null))),
    check (one_time_end is null or one_time_end > one_time_start),
    check (rec_until_date is null or rec_until_date >= rec_start_date),
    check ((rec_end_time is null) = (end_day_offset is null)),
    check (rec_end_time is null or end_day_offset > 0 or rec_end_time > rec_start_time)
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
    replacement_event_id integer unique references UserEvent (id) on delete restrict,
    primary key (event_id, original_start),
    check ((action = 'replace') = (replacement_event_id is not null)),
    check (replacement_event_id <> event_id)
);

create table LessonOverride
(
    lesson_id            integer primary key references Lesson (id) on delete restrict,
    hidden               integer not null check (hidden in (0, 1)),
    replacement_event_id integer unique references Lesson (id) on delete restrict,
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
    score       integer,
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
    academic_unit_id    integer references AcademicUnit (id),
    teacher_id          integer references Teacher (id),
    start_date          text check (start_date is null or date(start_date, '+0 days') is start_date),
    end_date            text check (end_date is null or date(end_date, '+0 days') is end_date),
    first_academic_week integer check (first_academic_week in (1, 2)),
    source_header       text,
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
    import_id      integer not null references RAW_ScheduleImport (id),
    schedule_id    integer not null references Schedule (id),
    page_key       text    not null check (trim(page_key) <> ''),
    selection_json text    not null check (json_valid(selection_json)),
    status         text    not null check (status in ('ok', 'partial', 'failed', 'empty')),
    is_active      integer not null default 0 check (is_active in (0, 1)),
    error          text,
    unique (import_id, schedule_id, page_key),
    unique (id, import_id),
    check (is_active = 0 or status in ('ok', 'partial'))
);

create table RAW_Lesson
(
    id           integer primary key autoincrement,
    import_id    integer not null references RAW_ScheduleImport (id),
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
    foreign key (page_id, import_id) references SchedulePageSource (id, import_id),
    check (ends_at is null or starts_at is null or ends_at > starts_at)
);

create table ScheduleLesson
(
    raw_lesson_id   integer not null references RAW_Lesson (id),
    lesson_id       integer not null references Lesson (id) on delete restrict,
    occurrence_date text check (occurrence_date is null or date(occurrence_date, '+0 days') is occurrence_date),
    primary key (raw_lesson_id, lesson_id)
);

-- только для прежнего массового загрузчика
create table ScheduleSource
(
    unit   integer not null references AcademicUnit (id),
    week   integer not null,
    day    integer not null,
    slot   integer not null,
    part   integer not null,
    lesson integer not null unique references Lesson (id) on delete cascade,
    seen   integer not null check (seen in (0, 1)),
    primary key (unit, week, day, slot, part)
);

create table ScheduleGroupSource
(
    source text primary key not null,
    unit   integer          not null unique references AcademicUnit (id) on delete cascade
);

-- представления
create view GameStatistics as
select g.id                                                     as game_id,
       g.name,
       g.enabled,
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
select distinct s.semester_id, s.id as schedule_id, sl.lesson_id, sl.occurrence_date
from Schedule s
         join SchedulePageSource p on p.schedule_id = s.id
         join RAW_Lesson r on r.page_id = p.id
         join ScheduleLesson sl on sl.raw_lesson_id = r.id
         join RAW_ScheduleImport i on i.id = p.import_id
where p.is_active = 1
  and (i.status = 'ok' or i.accepted_partial = 1)
  and (sl.occurrence_date is null or
       ((s.start_date is null or sl.occurrence_date >= s.start_date)
           and (s.end_date is null or sl.occurrence_date <= s.end_date)));
