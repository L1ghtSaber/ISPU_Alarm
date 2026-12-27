using System.Globalization;
using ISPU_Alarm.AppCore.Interfaces.DTO;
using ISPU_Alarm.AppCore.Interfaces.Repository;
using Microsoft.EntityFrameworkCore;

namespace ISPU_Alarm.DAL.Repositories;

internal sealed class StatisticsRepository(IspuAlarmContext context) : IStatisticsRepository
{
    public Task<List<GameStatisticsDto>> GetGameStatisticsAsync()
        => context.Database.SqlQuery<GameStatisticsDto>($"""
            select game_id as GameId, name as Name, enabled as Enabled, plays as Plays,
                   alarm_plays as AlarmPlays, free_plays as FreePlays,
                   result_type as ResultType, higher_is_better as HigherIsBetter, best_score as BestScore,
                   min_score as MinScore, max_score as MaxScore,
                   (select count(*) from AllGameRecord r where r.game_id=g.game_id and r.outcome='won') as Wins,
                   (select count(*) from AllGameRecord r where r.game_id=g.game_id and r.outcome='lost') as Losses,
                   (select avg(score) from AllGameRecord r where r.game_id=g.game_id and r.outcome in ('won','lost')) as AverageScore
            from GameStatistics g order by plays desc, game_id
            """).ToListAsync();

    public Task<List<AlarmStatisticsDto>> GetAlarmStatisticsAsync()
        => context.Database.SqlQuery<AlarmStatisticsDto>($"""
            select session_id as SessionId, repeats as Repeats, attempts as Attempts,
                   snoozes as Snoozes, elapsed_seconds as ElapsedSeconds
            from AlarmStatistics order by session_id desc
            """).ToListAsync();

    private static string Iso(DateOnly day) => day.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture);

    public Task<List<SleepRecordDto>> GetSleepAsync(DateOnly from, DateOnly through, CancellationToken token)
        => context.Database.SqlQuery<SleepRecordDto>($"""
            select id as Id, sleep_date as Day, started_at as StartedAt, finished_at as FinishedAt,
                   duration_minutes as DurationMinutes, session_id as SessionId
            from SleepRecord where sleep_date between {Iso(from)} and {Iso(through)}
            """).ToListAsync(token);

    public Task<List<HomeworkRecordDto>> GetHomeworkAsync(DateOnly from, DateOnly through, CancellationToken token)
        => context.Database.SqlQuery<HomeworkRecordDto>($"""
            select id as Id, homework_date as Day, started_at as StartedAt, finished_at as FinishedAt,
                   duration_minutes as DurationMinutes, session_id as SessionId
            from HomeworkRecord where homework_date between {Iso(from)} and {Iso(through)}
            """).ToListAsync(token);

    public Task<List<GameStatisticsDto>> GetGameStatisticsAsync(DateOnly from, DateOnly through, CancellationToken token)
        => context.Database.SqlQuery<GameStatisticsDto>($"""
            select g.id as GameId, g.name as Name, g.enabled as Enabled, g.result_type as ResultType,
                   g.higher_is_better as HigherIsBetter, count(r.id) as Plays,
                   count(a.game_record_id) as AlarmPlays, count(r.id)-count(a.game_record_id) as FreePlays,
                   count(*) filter (where r.outcome='won') as Wins, count(*) filter (where r.outcome='lost') as Losses,
                   avg(r.score) as AverageScore, min(r.score) as MinScore, max(r.score) as MaxScore,
                   case when g.higher_is_better=1 then max(r.score) else min(r.score) end as BestScore
            from Game g left join AllGameRecord r on r.game_id=g.id and r.outcome in ('won','lost')
                and r.started_at>={Iso(from)} and r.started_at<{Iso(through.AddDays(1))}
            left join AlarmGameRecord a on a.game_record_id=r.id
            group by g.id order by Plays desc, g.id
            """).ToListAsync(token);

    public Task<List<ReportAlarmDto>> GetSessionsAsync(DateOnly from, DateOnly through, CancellationToken token)
        => context.Database.SqlQuery<ReportAlarmDto>($"""
            with selected as (
                select id, outcome, first_fired_at, finished_at from AlarmSession
                where outcome in ('ringing','missed','dismissed')
                  and coalesce(first_fired_at,scheduled_at)>={Iso(from)}
                  and coalesce(first_fired_at,scheduled_at)<{Iso(through.AddDays(1))}
            ), actions as (
                select a.session_id, count(*) filter (where a.action='snooze') as snoozes,
                       count(*) filter (where a.action='attempt') as attempts,
                       max(a.sequence_no) filter (where a.action='attempt') as last_attempt
                from selected s join AlarmAction a on a.session_id=s.id group by a.session_id
            ), games as (
                select x.session_id, r.game_id,
                       max(a.sequence_no=x.last_attempt and r.outcome='won') as won_last
                from actions x join AlarmAction a on a.session_id=x.session_id and a.action='attempt'
                join AlarmGameRecord link on link.alarm_action_id=a.id
                join AllGameRecord r on r.id=link.game_record_id
                group by x.session_id, r.game_id
            )
            select s.id as SessionId, s.first_fired_at is not null as Fired, s.outcome as Outcome,
                   unixepoch(s.finished_at)-unixepoch(s.first_fired_at) as ElapsedSeconds,
                   coalesce(x.snoozes,0) as Snoozes, coalesce(x.attempts,0) as Attempts,
                   g.id as GameId, g.name as GameName, coalesce(p.won_last,0) as WonLastAttempt
            from selected s left join actions x on x.session_id=s.id
            left join games p on p.session_id=s.id left join Game g on g.id=p.game_id
            """).ToListAsync(token);

    public async Task<List<ReportLessonDto>> GetReportLessonsAsync(LessonOwnerDto owner, int[] semesterIds,
        CancellationToken token)
    {
        if (semesterIds.Length == 0 || owner.AcademicUnitId.HasValue == owner.TeacherId.HasValue) return [];
        string semesters = "[" + string.Join(",", semesterIds) + "]";
        var rows = await context.Database.SqlQuery<LessonRow>($"""
            select s.semester_id as SemesterId, l.id as LessonId, s.start_date as StartDate, s.end_date as EndDate,
                   s.first_academic_week as FirstWeek, l.week_number as Week, l.week_day_id as Day,
                   l.timeslot_id as Number, sl.occurrence_date as OccurrenceDate, sl.row_span as Span,
                   coalesce(sl.starts_at,substr(ts.start_time,1,2)*60+substr(ts.start_time,4,2)) as StartsAt,
                   coalesce(sl.ends_at,substr(ts.end_time,1,2)*60+substr(ts.end_time,4,2)) as EndsAt,
                   coalesce(sh.name,sub.name) as Subject, o.replacement_event_id is not null as Replaced,
                   case when s.teacher_id is null then
                       (select group_concat(coalesce(h.name,t.name),char(31)) from LessonTeacher x
                        join Teacher t on t.id=x.teacher_id
                        left join TeacherHistory h on h.teacher_id=t.id and h.semester_id=s.semester_id
                        where x.lesson_id=l.id)
                   else
                       (select group_concat(coalesce(h.name,u.full_name),char(31)) from LessonAcademicUnit x
                        join AcademicUnit u on u.id=x.academic_unit_id
                        left join AcademicUnitHistory h on h.academic_unit_id=u.id and h.semester_id=s.semester_id
                        where x.lesson_id=l.id)
                   end as Participants
            from ActiveScheduleLesson v join Schedule s on s.id=v.schedule_id
            join ScheduleLesson sl on sl.id=v.link_id
            left join LessonOverride o on o.lesson_id=v.lesson_id
            join Lesson l on l.id=coalesce(o.replacement_event_id,v.lesson_id)
            join UserEvent e on e.id=l.id and e.enabled=1 and e.kind='lesson'
            join Timeslot ts on ts.id=l.timeslot_id
            left join Subject sub on sub.id=l.subject_id
            left join SubjectHistory sh on sh.subject_id=sub.id and sh.semester_id=s.semester_id
            where s.semester_id in (select value from json_each({semesters}))
              and (s.teacher_id={owner.TeacherId} or s.academic_unit_id={owner.AcademicUnitId}
                   or s.academic_unit_id in (
                       select parent.id from AcademicUnit child join AcademicUnit parent
                         on parent.study_year=child.study_year and parent.name=child.name
                       where child.id={owner.AcademicUnitId} and child.sub_number is not null
                         and parent.sub_number is null))
              and coalesce(o.hidden,0)=0 and sl.continuation=0
              and (sl.raw_lesson_id is null or exists(
                  select 1 from RAW_Lesson r join SchedulePageSource p on p.id=r.page_id
                  join RAW_ScheduleImport i on i.id=r.import_id
                  where r.id=sl.raw_lesson_id and p.schedule_id=s.id and p.is_active=1
                    and (i.status='ok' or i.accepted_partial=1)))
            order by s.id, sl.id
            """).ToListAsync(token);

        return rows.Select(r => new ReportLessonDto(r.SemesterId, r.LessonId,
            new("", r.StartDate, r.EndDate, r.FirstWeek),
            new(r.Week, r.Day, r.Number, "", "")
            {
                Date = r.OccurrenceDate, RowSpan = r.Span, StartTime = TimeSpan.FromMinutes(r.StartsAt),
                EndTime = TimeSpan.FromMinutes(r.EndsAt)
            }, r.Subject, r.Participants?.Split((char)31) ?? [], r.Replaced)).ToList();
    }

    private sealed class LessonRow
    {
        public int SemesterId { get; set; }
        public int LessonId { get; set; }
        public DateOnly? StartDate { get; set; }
        public DateOnly? EndDate { get; set; }
        public int? FirstWeek { get; set; }
        public int Week { get; set; }
        public int Day { get; set; }
        public int Number { get; set; }
        public DateOnly? OccurrenceDate { get; set; }
        public int Span { get; set; }
        public int StartsAt { get; set; }
        public int EndsAt { get; set; }
        public string? Subject { get; set; }
        public string? Participants { get; set; }
        public bool Replaced { get; set; }
    }
}
