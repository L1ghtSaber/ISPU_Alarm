create index ix_lesson_week on Lesson (week_number, week_day_id, timeslot_id);

create index ix_unit_lesson on LessonAcademicUnit (academic_unit_id, lesson_id);

create index ix_teacher_lesson on LessonTeacher (teacher_id, lesson_id);

create index ix_classroom_lesson on LessonClassroom (classroom_id, lesson_id);

create index ix_alarm_anchor on Alarm (anchor_event_id);

create index ix_pause on EventPause (event_id, from_date, through_date);

create unique index ix_first_action on AlarmAction (session_id, action) where action in ('first', 'dismiss');

create index ix_sleep_date on SleepRecord (sleep_date);

create index ix_homework_date on HomeworkRecord (homework_date);

create index ix_game_time on AllGameRecord (game_id, started_at);

create index ix_game_action on AlarmGameRecord (alarm_action_id);

create index ix_unit_group on AcademicUnit (study_year, name, sub_number);

create unique index ix_unit_schedule on Schedule (semester_id, source, schedule_type_id, academic_unit_id,
                                                  ifnull(start_date, ''),
                                                  ifnull(end_date, '')) where academic_unit_id is not null;

create unique index ix_teacher_schedule on Schedule (semester_id, source, schedule_type_id, teacher_id,
                                                     ifnull(start_date, ''),
                                                     ifnull(end_date, '')) where teacher_id is not null;

create index ix_history on RAW_ScheduleImport (semester_id, fetched_at desc);

create unique index ix_active_page on SchedulePageSource (schedule_id, page_key) where is_active = 1;

create index ix_raw_page on RAW_Lesson (page_id, import_id);

create index ix_raw_import on RAW_Lesson (import_id);

create index ix_source_lesson on ScheduleLesson (lesson_id, occurrence_date);
