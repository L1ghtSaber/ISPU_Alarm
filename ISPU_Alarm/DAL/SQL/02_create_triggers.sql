create trigger Questionnaire_unit_insert
    before insert
    on Questionnaire
    when new.academic_unit_id is not null and (select sub_number
                                               from AcademicUnit
                                               where id = new.academic_unit_id) is null
begin
    select raise(abort, 'Укажите подгруппу.');
end;

create trigger Questionnaire_unit_update
    before update
    on Questionnaire
    when new.academic_unit_id is not null and (select sub_number
                                               from AcademicUnit
                                               where id = new.academic_unit_id) is null
begin
    select raise(abort, 'Укажите подгруппу.');
end;

-- расписание может принадлежать целой группе без подгрупп
create trigger ScheduleViewState_unit_insert
    before insert
    on ScheduleViewState
    when new.last_academic_unit_id is not null and (select sub_number
                                                    from AcademicUnit
                                                    where id = new.last_academic_unit_id) is null
begin
    select raise(abort, 'Укажите подгруппу.');
end;

create trigger ScheduleViewState_unit_update
    before update
    on ScheduleViewState
    when new.last_academic_unit_id is not null and (select sub_number
                                                    from AcademicUnit
                                                    where id = new.last_academic_unit_id) is null
begin
    select raise(abort, 'Укажите подгруппу.');
end;

create trigger keep_subgroup
    before update of sub_number
    on AcademicUnit
    when new.sub_number is null and (
        exists(select 1
               from Questionnaire
               where academic_unit_id = old.id)
            or exists(select 1
                      from Schedule
                      where academic_unit_id = old.id)
            or exists(select 1
                      from ScheduleViewState
                      where last_academic_unit_id = old.id))
begin
    select raise(abort, 'Подгруппа уже используется.');
end;

create trigger fixed_event_kind
    before update of kind
    on UserEvent
    when new.kind <> old.kind
begin
    select raise(abort, 'Тип события изменять нельзя.');
end;

create trigger Alarm_kind_insert
    before insert
    on Alarm
    when (select kind
          from UserEvent
          where id = new.id) is not 'alarm'
begin
    select raise(abort, 'Неверный тип события.');
end;

create trigger Alarm_kind_update
    before update
    on Alarm
    when (select kind
          from UserEvent
          where id = new.id) is not 'alarm'
begin
    select raise(abort, 'Неверный тип события.');
end;

create trigger Lesson_kind_insert
    before insert
    on Lesson
    when (select kind
          from UserEvent
          where id = new.id) is not 'lesson'
begin
    select raise(abort, 'Неверный тип события.');
end;

create trigger Lesson_kind_update
    before update
    on Lesson
    when (select kind
          from UserEvent
          where id = new.id) is not 'lesson'
begin
    select raise(abort, 'Неверный тип события.');
end;

create trigger EventTiming_duration_insert
    before insert
    on EventTiming
    when ((select kind
           from UserEvent
           where id = new.event_id) = 'alarm') <>
         (new.one_time_end is null and new.rec_end_time is null)
        or exists(select 1
                  from Alarm
                  where id = new.event_id
                    and mode <> 'standalone')
begin
    select raise(abort, 'Проверьте окончание события или режим будильника.');
end;

create trigger EventTiming_duration_update
    before update
    on EventTiming
    when ((select kind
           from UserEvent
           where id = new.event_id) = 'alarm') <>
         (new.one_time_end is null and new.rec_end_time is null)
        or exists(select 1
                  from Alarm
                  where id = new.event_id
                    and mode <> 'standalone')
begin
    select raise(abort, 'Проверьте окончание события или режим будильника.');
end;

create trigger Alarm_mode_insert
    before insert
    on Alarm
    when (new.mode <> 'standalone' and exists(select 1
                                              from EventTiming
                                              where event_id = new.id))
        or exists(select 1
                  from UserEvent
                  where id = new.anchor_event_id
                    and kind = 'alarm')
begin
    select raise(abort, 'Недопустимая привязка будильника.');
end;

create trigger Alarm_mode_update
    before update
    on Alarm
    when (new.mode <> 'standalone' and exists(select 1
                                              from EventTiming
                                              where event_id = new.id))
        or exists(select 1
                  from UserEvent
                  where id = new.anchor_event_id
                    and kind = 'alarm')
begin
    select raise(abort, 'Недопустимая привязка будильника.');
end;

create trigger AlarmGameRecord_attempt_insert
    before insert
    on AlarmGameRecord
    when (select action
          from AlarmAction
          where id = new.alarm_action_id) is not 'attempt'
begin
    select raise(abort, 'Укажите попытку выключения.');
end;

create trigger AlarmGameRecord_attempt_update
    before update
    on AlarmGameRecord
    when (select action
          from AlarmAction
          where id = new.alarm_action_id) is not 'attempt'
begin
    select raise(abort, 'Укажите попытку выключения.');
end;

create trigger SchedulePageSource_coverage_insert
    before insert
    on SchedulePageSource
    when new.schedule_id is not null and not exists(select 1
                    from RAW_ScheduleImport i
                             join Schedule s on s.id = new.schedule_id
                    where i.id = new.import_id
                      and i.semester_id = s.semester_id
                      and i.schedule_type_id = s.schedule_type_id
                      and i.requested_role = case when s.teacher_id is null then 'student' else 'teacher' end
                      and (new.is_active = 0 or (i.status = 'ok' and new.status = 'ok') or i.accepted_partial = 1))
begin
    select raise(abort, 'Проверьте семестр, тип, роль и согласие на частичный импорт.');
end;

create trigger SchedulePageSource_coverage_update
    before update
    on SchedulePageSource
    when new.schedule_id is not null and not exists(select 1
                    from RAW_ScheduleImport i
                             join Schedule s on s.id = new.schedule_id
                    where i.id = new.import_id
                      and i.semester_id = s.semester_id
                      and i.schedule_type_id = s.schedule_type_id
                      and i.requested_role = case when s.teacher_id is null then 'student' else 'teacher' end
                      and (new.is_active = 0 or (i.status = 'ok' and new.status = 'ok') or i.accepted_partial = 1))
begin
    select raise(abort, 'Проверьте семестр, тип, роль и согласие на частичный импорт.');
end;

create trigger ScheduleLesson_partial_insert
    before insert on ScheduleLesson
    when new.raw_lesson_id is not null and not exists(
        select 1 from RAW_Lesson r
                 join SchedulePageSource p on p.id = r.page_id
                 join RAW_ScheduleImport i on i.id = r.import_id
        where r.id = new.raw_lesson_id and p.schedule_id = new.schedule_id
          and p.is_active = 1 and (i.status = 'ok' or i.accepted_partial = 1)
          and (r.parse_status = 'ok' or (r.parse_status = 'partial' and i.accepted_partial = 1)))
begin
    select raise(abort, 'Проверьте источник занятия и подтверждение частичного импорта.');
end;

create trigger ScheduleLesson_partial_update
    before update of schedule_id, raw_lesson_id on ScheduleLesson
    when new.raw_lesson_id is not null and not exists(
        select 1 from RAW_Lesson r
                 join SchedulePageSource p on p.id = r.page_id
                 join RAW_ScheduleImport i on i.id = r.import_id
        where r.id = new.raw_lesson_id and p.schedule_id = new.schedule_id
          and p.is_active = 1 and (i.status = 'ok' or i.accepted_partial = 1)
          and (r.parse_status = 'ok' or (r.parse_status = 'partial' and i.accepted_partial = 1)))
begin
    select raise(abort, 'Проверьте источник занятия и подтверждение частичного импорта.');
end;

create trigger game_action_kind
    before update of action
    on AlarmAction
    when new.action <> 'attempt' and exists(select 1
                                            from AlarmGameRecord
                                            where alarm_action_id = old.id)
begin
    select raise(abort, 'С попыткой связана игра.');
end;

create trigger protected_import
    before update of semester_id,schedule_type_id,requested_role,status,accepted_partial
    on RAW_ScheduleImport
    when exists(select 1
                from SchedulePageSource
                where import_id = old.id)
        and (new.semester_id is not old.semester_id or new.schedule_type_id is not old.schedule_type_id
            or new.requested_role is not old.requested_role
            or (old.accepted_partial = 1 and new.accepted_partial = 0)
            or (old.status <> 'pending' and old.status <> new.status))
begin
    select raise(abort, 'Нельзя изменить источник сохранённых страниц.');
end;

create trigger protected_schedule
    before update of semester_id,source,schedule_type_id,teacher_id,academic_unit_id
    on Schedule
    when (exists(select 1 from SchedulePageSource where schedule_id = old.id)
          or exists(select 1 from ScheduleLesson where schedule_id = old.id))
        and (new.source <> old.source or new.semester_id <> old.semester_id or new.schedule_type_id <> old.schedule_type_id
            or new.teacher_id is not old.teacher_id or new.academic_unit_id is not old.academic_unit_id)
begin
    select raise(abort, 'Создайте отдельное расписание для другого семестра или владельца.');
end;

create trigger Subject_history
    before update of name on Subject
    when old.name <> new.name
begin
    insert into SubjectHistory(semester_id, subject_id, name)
    select id, old.id, old.name from PastSemester where true
    on conflict do nothing;
end;

create trigger Teacher_history
    before update of name on Teacher
    when old.name <> new.name
begin
    insert into TeacherHistory(semester_id, teacher_id, name)
    select id, old.id, old.name from PastSemester where true
    on conflict do nothing;
end;

create trigger Classroom_history
    before update of name on Classroom
    when old.name <> new.name
begin
    insert into ClassroomHistory(semester_id, classroom_id, name)
    select id, old.id, old.name from PastSemester where true
    on conflict do nothing;
end;

create trigger AcademicUnit_history
    before update of full_name on AcademicUnit
    when old.full_name <> new.full_name
begin
    insert into AcademicUnitHistory(semester_id, academic_unit_id, name)
    select id, old.id, old.full_name from PastSemester where true
    on conflict do nothing;
end;

create trigger Teacher_delete
    before delete on Teacher
begin
    select raise(abort, 'Сначала измените владельца в анкете.')
    where exists(select 1 from Questionnaire where teacher_id = old.id);

    delete from UserEvent
    where id in (select x.lesson_id from LessonTeacher x
                 where x.teacher_id = old.id
                   and not exists(select 1 from LessonTeacher y
                                  where y.lesson_id = x.lesson_id and y.teacher_id <> old.id)
                   and not exists(select 1 from LessonAcademicUnit z where z.lesson_id = x.lesson_id));
end;

create trigger AcademicUnit_delete
    before delete on AcademicUnit
begin
    select raise(abort, 'Сначала измените владельца в анкете.')
    where exists(select 1 from Questionnaire where academic_unit_id = old.id);

    delete from UserEvent
    where id in (select x.lesson_id from LessonAcademicUnit x
                 where x.academic_unit_id = old.id
                   and not exists(select 1 from LessonAcademicUnit y
                                  where y.lesson_id = x.lesson_id and y.academic_unit_id <> old.id)
                   and not exists(select 1 from LessonTeacher z where z.lesson_id = x.lesson_id));
end;

create trigger Schedule_detach
    before delete on Schedule
begin
    update SchedulePageSource set is_active = 0 where schedule_id = old.id;
end;

create trigger SchedulePageSource_required
    before insert on SchedulePageSource when new.schedule_id is null
begin
    select raise(abort, 'Укажите расписание страницы.');
end;

create trigger Lesson_moved
    after update of timeslot_id, week_day_id, week_number on Lesson
    when old.timeslot_id <> new.timeslot_id or old.week_day_id <> new.week_day_id
        or old.week_number <> new.week_number
begin
    update ScheduleLesson set starts_at = null, ends_at = null, row_span = 1, continuation = 0,
        occurrence_date = case when old.week_day_id = new.week_day_id and old.week_number = new.week_number
                               then occurrence_date end
    where lesson_id = new.id;
end;

create trigger alarm_anchor_lost
    before delete on UserEvent
    when old.kind <> 'alarm'
begin
    update UserEvent set enabled = 0, updated_at = current_timestamp
    where id in (select id from Alarm where anchor_event_id = old.id);
    update Alarm set anchor_event_id = null, lost_anchor = 1 where anchor_event_id = old.id;
end;

create trigger alarm_anchor_required
    before update of enabled on UserEvent
    when new.enabled = 1 and exists(select 1 from Alarm where id = new.id and lost_anchor = 1)
begin
    select raise(abort, 'Выберите новый источник будильника.');
end;

create trigger alarm_new_anchor
    before insert on Alarm when new.lost_anchor = 1
begin
    select raise(abort, 'Укажите источник будильника.');
end;

create trigger alarm_disabled_anchor
    before update on Alarm when new.lost_anchor = 1 and exists(
        select 1 from UserEvent where id = new.id and enabled = 1)
begin
    select raise(abort, 'Укажите источник будильника.');
end;

create trigger AcademicUnit_unlink
    after delete on AcademicUnit
    when old.sub_number is null
begin
    delete from ScheduleLesson
    where schedule_id in (select s.id from Schedule s join AcademicUnit u on u.id = s.academic_unit_id
                          where u.study_year = old.study_year and u.name = old.name and u.sub_number is not null)
      and not exists(select 1 from Schedule s join LessonOwner o on o.academic_unit_id = s.academic_unit_id
                     where s.id = ScheduleLesson.schedule_id and o.lesson_id = ScheduleLesson.lesson_id);
end;

create trigger fixed_raw_lesson
    before update on RAW_Lesson
    when exists(select 1 from RAW_ScheduleImport where id = old.import_id and status <> 'pending')
begin
    select raise(abort, 'Исходное занятие сохранённой загрузки изменять нельзя.');
end;

create trigger fixed_page_content
    before update of import_id, page_key, selection_json, status, error on SchedulePageSource
    when exists(select 1 from RAW_ScheduleImport where id = old.import_id and status <> 'pending')
begin
    select raise(abort, 'Содержимое сохранённой страницы изменять нельзя.');
end;

create trigger fixed_import_content
    before update of source_url, target, fetched_at, study_year, parser_version, error on RAW_ScheduleImport
    when old.status <> 'pending'
begin
    select raise(abort, 'Исходные данные загрузки изменять нельзя.');
end;

create trigger ScheduleLesson_context_insert
    before insert on ScheduleLesson
    when exists(select 1 from ScheduleLesson x
                join Schedule s on s.id = x.schedule_id
                join Schedule target on target.id = new.schedule_id
                where x.lesson_id = new.lesson_id
                  and (s.semester_id <> target.semester_id or s.source <> target.source
                       or s.schedule_type_id <> target.schedule_type_id))
begin
    select raise(abort, 'Одно занятие должно относиться к одному семестру, источнику и виду расписания.');
end;

create trigger EventException_kind_insert
    before insert on EventException
    when new.action = 'replace' and
         (select kind from UserEvent where id = new.event_id) <>
         (select kind from UserEvent where id = new.replacement_event_id)
begin
    select raise(abort, 'Тип замены должен совпадать с типом события.');
end;

create trigger ScheduleLesson_context_update
    before update on ScheduleLesson
    when exists(select 1 from ScheduleLesson x
                join Schedule s on s.id = x.schedule_id
                join Schedule target on target.id = new.schedule_id
                where x.lesson_id = new.lesson_id
                  and (s.semester_id <> target.semester_id or s.source <> target.source
                       or s.schedule_type_id <> target.schedule_type_id))
begin
    select raise(abort, 'Одно занятие должно относиться к одному семестру, источнику и виду расписания.');
end;

create trigger EventException_kind_update
    before update on EventException
    when new.action = 'replace' and
         (select kind from UserEvent where id = new.event_id) <>
         (select kind from UserEvent where id = new.replacement_event_id)
begin
    select raise(abort, 'Тип замены должен совпадать с типом события.');
end;
