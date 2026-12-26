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
                   min_score as MinScore, max_score as MaxScore
            from GameStatistics order by plays desc, game_id
            """).ToListAsync();

    public Task<List<AlarmStatisticsDto>> GetAlarmStatisticsAsync()
        => context.Database.SqlQuery<AlarmStatisticsDto>($"""
            select session_id as SessionId, repeats as Repeats, attempts as Attempts,
                   snoozes as Snoozes, elapsed_seconds as ElapsedSeconds
            from AlarmStatistics order by session_id desc
            """).ToListAsync();
}
