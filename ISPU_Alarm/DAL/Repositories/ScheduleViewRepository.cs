using ISPU_Alarm.AppCore.DomainModel;
using ISPU_Alarm.AppCore.Interfaces.DTO;
using ISPU_Alarm.AppCore.Interfaces.Repository;
using ISPU_Alarm.DAL.PersistenceModel;
using Microsoft.EntityFrameworkCore;
using ISPU_Alarm.AppCore.Enums;

namespace ISPU_Alarm.DAL.Repositories;

internal sealed class ScheduleViewRepository(IspuAlarmContext context) : IScheduleViewRepository
{
    public Task<List<AlarmRuleDto>> GetAlarmRulesAsync()
        => context.Database.SqlQuery<AlarmRuleDto>($"""
            select a.id as Id, a.mode as Mode, a.anchor_event_id as AnchorEventId,
                   a.offset_minutes as OffsetMinutes, a.semester_id as SemesterId,
                   a.use_questionnaire as UseQuestionnaire, a.days_of_week as DaysOfWeek,
                   a.from_date as FromDate, a.through_date as ThroughDate,
                   case a.mode when 'wake_up' then q.wake_up_time when 'homework' then q.start_homework_time
                        when 'first_lesson' then -(q.travel_minutes+q.get_ready_minutes+q.extra_before_lesson_minutes)
                   end as ProfileMinutes
            from Alarm a join UserEvent e on e.id=a.id left join Questionnaire q on q.id=1
            where e.enabled=1 and e.kind='alarm'
            """).ToListAsync();

    public Task<List<EventPause>> GetAlarmPausesAsync()
        => context.Set<EventPause>().AsNoTracking().Where(p => p.Scope == "all_alarms").ToListAsync();

    public Task<List<UserEvent>> GetCalendarEventsAsync()
        => context.UserEvents.AsNoTracking().Where(e => e.Enabled &&
            (e.Kind != EventKind.LESSON || e.Pauses.Any() || e.Exceptions.Any()))
            .Include(e => e.Timing).Include(e => e.Pauses).Include(e => e.Exceptions)
            .AsSplitQuery().ToListAsync();

    public async Task<ScheduleViewDto> GetAsync()
    {
        var state = await context.ScheduleViewStates.AsNoTracking().SingleOrDefaultAsync(s => s.Id == 1);
        return new(state?.LastAcademicUnitId, state?.LastTeacherId, state?.SemesterId);
    }

    public async Task SetSemesterAsync(int? id)
    {
        var state = await GetOrCreateAsync();
        state.SemesterId = id;
    }

    private async Task<ScheduleViewState> GetOrCreateAsync()
    {
        var state = await context.ScheduleViewStates.FindAsync(1);
        if (state == null)
        {
            state = new ScheduleViewState { Id = 1 };
            context.ScheduleViewStates.Add(state);
        }
        return state;
    }

    public async Task SetLastOwnerAsync(int? academicUnitId, int? teacherId)
    {
        var state = await GetOrCreateAsync();
        if (academicUnitId.HasValue) state.LastAcademicUnitId = academicUnitId;
        if (teacherId.HasValue) state.LastTeacherId = teacherId;
    }

    public Task<List<Semester>> GetSemestersAsync()
        => context.Semesters.AsNoTracking().OrderByDescending(s => s.StartYear)
            .ThenByDescending(s => s.Term).ToListAsync();

    public Task<List<ScheduleHistoryDto>> GetHistoryAsync()
        => context.Database.SqlQuery<ScheduleHistoryDto>($"""
            select i.id as Id, i.semester_id as SemesterId, t.source_label as ScheduleType,
                   i.target as Target, i.requested_role as Role, i.fetched_at as FetchedAt,
                   json_extract(p.selection_json,'$.id') as ExternalId,
                   json_extract(p.selection_json,'$.subgroup') as Subgroup,
                   i.status as Status, i.error as Error,
                   i.page_count as PageCount, i.is_active as IsActive, i.study_year as StudyYear,
                   i.lesson_count as LessonCount, i.full_count as FullCount, i.partial_count as PartialCount
            from ScheduleHistory i left join ScheduleType t on t.id=i.schedule_type_id
            left join SchedulePageSource p on p.id=(select x.id from SchedulePageSource x
                where x.import_id=i.id order by x.is_active desc, x.id limit 1)
            order by i.fetched_at desc, i.id desc
            """).ToListAsync();
}
