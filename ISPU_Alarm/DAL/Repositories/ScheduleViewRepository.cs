using ISPU_Alarm.AppCore.DomainModel;
using ISPU_Alarm.AppCore.Interfaces.DTO;
using ISPU_Alarm.AppCore.Interfaces.Repository;
using ISPU_Alarm.DAL.PersistenceModel;
using Microsoft.EntityFrameworkCore;

namespace ISPU_Alarm.DAL.Repositories;

internal sealed class ScheduleViewRepository(IspuAlarmContext context) : IScheduleViewRepository
{
    public Task<List<UserEvent>> GetPersonalEventsAsync()
        => context.UserEvents.AsNoTracking().Where(e => e.Enabled && e.Kind == EventKind.PERSONAL)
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
                   (select count(*) from SchedulePageSource x where x.import_id=i.id) as PageCount
            from RAW_ScheduleImport i left join ScheduleType t on t.id=i.schedule_type_id
            join SchedulePageSource p on p.import_id=i.id and p.is_active=1
            where (i.status='ok' or i.accepted_partial=1)
            order by i.fetched_at desc, i.id desc
            """).ToListAsync();
}
