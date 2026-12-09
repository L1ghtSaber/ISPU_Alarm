PRAGMA foreign_keys = ON;

BEGIN;

create table AcademicUnit (
	id integer primary key autoincrement,
	study_year integer check(study_year between 1 and 5),
	number integer check(number between 1 and 4),
	name text,
	full_name text unique
);


create table Teacher (
	id integer primary key autoincrement,
	name text
);

create table UserEvent (
    id integer primary key autoincrement,
    title text not null,
    description text,
    enabled integer not null default 1 check (enabled in (0, 1)),
    created_at text not null default CURRENT_TIMESTAMP,
    updated_at text not null default CURRENT_TIMESTAMP
);

create table PersonalEvent (
    id integer primary key references UserEvent(id) on delete cascade,
    is_recurring integer not null default 0 check (is_recurring in (0, 1)),
    one_time_start text,
    one_time_end text,
    days_of_week integer check (days_of_week between 1 and 127), 						-- битовая маска 1+2+...+64
    rec_start_time text,
    rec_end_time text,
    check (
        (is_recurring = 0
            and one_time_start is not null
            and one_time_end is not null)
        or
        (is_recurring = 1
            and days_of_week is not null
            and rec_start_time is not null)
    )
);

create table Game (
    id integer primary key autoincrement,
    name text not null unique,
    enabled integer not null default 1 check (enabled in (0, 1)),
    updated_at text not null default CURRENT_TIMESTAMP
);

create table Alarm (
    id integer primary key autoincrement,
    user_event_id integer references UserEvent(id) on delete set null,
    is_recurring integer not null default 0 check (is_recurring in (0, 1)),
    one_time_at text,
    days_of_week integer check (days_of_week between 1 and 127),
    rec_time text,
    enabled integer not null default 1 check (enabled in (0, 1)),
    game_enabled integer not null default 0 check (game_enabled in (0, 1)),
    sound_enabled integer not null default 1 check (sound_enabled in (0, 1)),
    melody text,
    vibration_enabled integer not null default 1 check (vibration_enabled in (0, 1)),
    repeat_enabled integer not null default 0 check (repeat_enabled in (0, 1)),
    repeat_interval text,
    repeat_max_count integer,
    snooze_seconds integer,
    flashlight_blink integer not null default 0 check (flashlight_blink in (0, 1)),
    created_at text not null default CURRENT_TIMESTAMP,
    updated_at text not null default CURRENT_TIMESTAMP,
    check (
        (is_recurring = 0
            and one_time_at is not null)
        or
        (is_recurring = 1
            and days_of_week is not null
            and rec_time is not null)
    )
);

create table UserSettings (
    id integer primary key default 1 check (id = 1),
    theme_color text,
    button_sounds_enabled integer not null default 1 check (button_sounds_enabled in (0, 1)),
    font_family text,
    notifications_enabled integer not null default 1 check (notifications_enabled in (0, 1)),
    updated_at text not null default CURRENT_TIMESTAMP
);

create table GameRecord (
    id integer primary key autoincrement,
    game_id integer not null unique references Game(id) on delete cascade,
    record_value integer not null,
    updated_at text not null default CURRENT_TIMESTAMP
);

create table Questionnaire (
    id integer primary key default 1 check (id = 1),
    role text check (role in ('student', 'teacher')),
    academic_unit_id integer references AcademicUnit(id) on delete set null,
    teacher_id integer references Teacher(id) on delete set null,
    travel_minutes integer check (travel_minutes between 0 and 1440),
    get_ready_minutes integer check (get_ready_minutes between 0 and 1440),
    extra_before_lesson_minutes integer check (extra_before_lesson_minutes between 0 and 1440),
    homework_interval_minutes integer check (homework_interval_minutes between 0 and 1440),
    sleep_minutes integer check (sleep_minutes between 0 and 1440),
    wake_up_time text,
    leave_home_time text,
    arrive_university_time text,
    start_homework_time text,
    last_academic_unit_id integer references AcademicUnit(id) on delete set null,
    last_teacher_id integer references Teacher(id) on delete set null,
    updated_at text not null default CURRENT_TIMESTAMP,
    constraint questionnaire_target_matches_role check (
        not (academic_unit_id is not null and teacher_id is not null)
        and (academic_unit_id is null or role = 'student')
        and (teacher_id is null or role = 'teacher')
    )
);

create table Subject (
	id integer primary key autoincrement,
	name text unique not null
);

create table Timeslot (
	id integer primary key check(id between 1 and 7),
	start_time text not null,
	end_time text not null
);

create table Classroom (
	id integer primary key autoincrement,
	name text unique not null
);

create table WeekDay (
	id integer primary key check(id between 1 and 7),
	short_name text unique not null,
	name text unique not null
);

create table LessonType (
	id integer primary key check(id between 1 and 16),
	name text unique not null
);

create table Lesson (
    id integer primary key references UserEvent(id) on delete cascade,
    timeslot_id integer references Timeslot(id) on delete set null,
    week_day_id integer references WeekDay(id) on delete set null,
    week_number integer check (week_number between 1 and 2),
    lesson_type_id integer references LessonType(id) on delete set null,
    academic_unit_id integer references AcademicUnit(id) on delete set null,
    subject_id integer references Subject(id) on delete set null,
    note text
);

-- несколько преподавателей и аудиторий у одного занятия.
create table LessonTeacher (
    lesson_id integer not null references Lesson(id) on delete cascade,
    teacher_id integer not null references Teacher(id) on delete cascade,
    primary key (lesson_id, teacher_id)
);

create table LessonClassroom (
    lesson_id integer not null references Lesson(id) on delete cascade,
    classroom_id integer not null references Classroom(id) on delete cascade,
    primary key (lesson_id, classroom_id)
);

-- индекс не уникальный: несколько занятий могут занимать одну пару.
create index ix_lesson_schedule on Lesson(academic_unit_id, week_number, week_day_id, timeslot_id);
create index ix_lesson_week on Lesson(week_number, week_day_id, timeslot_id);
create index ix_lesson_teacher on LessonTeacher(teacher_id, lesson_id);
create index ix_lesson_classroom on LessonClassroom(classroom_id, lesson_id);

create table RAW_ScheduleImport (
    id integer primary key autoincrement,
    source_url text,
    fetched_at text default CURRENT_TIMESTAMP,
    status text,															-- 'ok', 'partial', 'failed'
    parser_version text,
    raw_payload text,														-- JSON в виде текста
    error text
);

create table RAW_Lesson (
    id integer primary key autoincrement,
    import_id integer references RAW_ScheduleImport(id) on delete cascade,
    raw_text text not null,   												-- строка из stable.json
    parsed_json text,        												-- JSON в виде текста
    parse_status text,        												-- 'ok', 'partial', 'failed'
    parse_error text,
    lesson_id integer references Lesson(id) on delete set null 				-- если удалось нормализовать
);

insert into WeekDay (id, short_name, name) values
    (1, 'Пн', 'Понедельник'),
    (2, 'Вт', 'Вторник'),
    (3, 'Ср', 'Среда'),
    (4, 'Чт', 'Четверг'),
    (5, 'Пт', 'Пятница'),
    (6, 'Сб', 'Суббота'),
    (7, 'ВС', 'Воскресенье');

insert into Timeslot (id, start_time, end_time) values
    (1, '08:00:00', '09:35:00'),
    (2, '09:50:00', '11:25:00'),
    (3, '11:40:00', '13:15:00'),
    (4, '14:00:00', '15:35:00'),
    (5, '15:50:00', '17:25:00'),
    (6, '17:40:00', '19:15:00'),
    (7, '19:25:00', '21:00:00');

insert into LessonType (id, name) values
    (1, 'лек.'), (2, 'сем.'), (3, 'лаб.'), (4, 'пр.'),
    (5, 'зач.'), (6, 'экз.'), (7, 'конс.'), (8, 'к.раб.'),
    (9, 'к.пр.'), (10, 'практ.'), (11, 'др.');

PRAGMA user_version = 1;
COMMIT;
