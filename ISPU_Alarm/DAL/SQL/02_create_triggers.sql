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
    when not exists(select 1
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
    when not exists(select 1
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
    before insert
    on ScheduleLesson
    when exists(select 1
                from RAW_Lesson r
                         join RAW_ScheduleImport i on i.id = r.import_id
                where r.id = new.raw_lesson_id
                  and r.page_id is not null
                  and (i.status not in ('ok', 'partial') or (i.status = 'partial' and i.accepted_partial = 0)
                    or (r.parse_status <> 'ok' and i.accepted_partial = 0)))
begin
    select raise(abort, 'Частичный импорт требует подтверждения.');
end;

create trigger ScheduleLesson_partial_update
    before update
    on ScheduleLesson
    when exists(select 1
                from RAW_Lesson r
                         join RAW_ScheduleImport i on i.id = r.import_id
                where r.id = new.raw_lesson_id
                  and r.page_id is not null
                  and (i.status not in ('ok', 'partial') or (i.status = 'partial' and i.accepted_partial = 0)
                    or (r.parse_status <> 'ok' and i.accepted_partial = 0)))
begin
    select raise(abort, 'Частичный импорт требует подтверждения.');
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
    before update of semester_id,schedule_type_id,teacher_id,academic_unit_id
    on Schedule
    when exists(select 1
                from SchedulePageSource
                where schedule_id = old.id)
        and (new.semester_id <> old.semester_id or new.schedule_type_id <> old.schedule_type_id
            or new.teacher_id is not old.teacher_id or new.academic_unit_id is not old.academic_unit_id)
begin
    select raise(abort, 'Создайте отдельное расписание для другого семестра или владельца.');
end;
