insert into UserSettings(id)
values (1);

insert into WeekDay (id, short_name, name)
values (1, 'ПН', 'Понедельник'),
       (2, 'ВТ', 'Вторник'),
       (3, 'СР', 'Среда'),
       (4, 'ЧТ', 'Четверг'),
       (5, 'ПТ', 'Пятница'),
       (6, 'СБ', 'Суббота'),
       (7, 'ВС', 'Воскресенье');

insert into Timeslot (id, start_time, end_time)
values (1, '08:00:00', '09:35:00'),
       (2, '09:50:00', '11:25:00'),
       (3, '11:40:00', '13:15:00'),
       (4, '14:00:00', '15:35:00'),
       (5, '15:50:00', '17:25:00'),
       (6, '17:40:00', '19:15:00'),
       (7, '19:25:00', '21:00:00');

insert into LessonType (id, name)
values (1, 'лек.'),
       (2, 'сем.'),
       (3, 'лаб.'),
       (4, 'пр.'),
       (5, 'зач.'),
       (6, 'экз.'),
       (7, 'конс.'),
       (8, 'к.раб.'),
       (9, 'к.пр.'),
       (10, 'практ.'),
       (11, 'др.'),
       (12, 'д.зач.');

insert into ScheduleType(category, source_label)
values ('лекционное', 'лекционное'),
       ('постоянное', 'постоянное'),
       ('зачетов', 'зачетов'),
       ('экзаменов', 'экзаменов');

insert into Semester(start_year, term)
select cast(strftime('%Y', 'now', 'localtime') as integer) -
       (strftime('%m', 'now', 'localtime') < '09'), term
from (select 1 as term union all select 2);
