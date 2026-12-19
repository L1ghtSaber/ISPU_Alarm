using ISPU_Alarm.AppCore.Interfaces.DTO;
using ISPU_Alarm.AppCore.Interfaces.Services;
using ISPU_Alarm.AppCore.Helpers;

namespace ISPU_Alarm.DAL.ApiClients;

public sealed class ScheduleImporter : IScheduleImporter
{
    public Task<List<string>> GetScheduleTypesAsync(CancellationToken cancellationToken = default)
        => TargetedScheduleClient.GetScheduleTypesAsync(cancellationToken);

    public Task<ScheduleDownloadDto> DownloadScheduleAsync(string scheduleType, bool isTeacher, string target,
        IProgress<string>? progress = null, CancellationToken cancellationToken = default)
        => TargetedScheduleClient.DownloadAsync(scheduleType, isTeacher, target, progress, cancellationToken);

    public async Task<ScheduleDownloadDto> DownloadAllAsync(IProgress<string> progress)
    {
        var groups = await BulkScheduleClient.DownloadAsync(progress);
        var pages = new List<ScheduleDownloadPageDto>();
        foreach (var group in groups)
        {
            var owner = new ScheduleOwnerDto(group.Name, group.ExternalId, group.Faculty, group.Subgroup);
            var slots = new List<ScheduleSlotDto>();
            foreach (var cell in group.Slots.Where(c => !string.IsNullOrWhiteSpace(c.Text)))
            {
                var slot = new ScheduleSlotDto(cell.Week, cell.Day, cell.Number, cell.Text, cell.Kind);
                foreach (var part in LessonParser.Parse(cell.Text, includeKind: false, divideMultiple: true))
                {
                    var kind = part.Kind.Length == 0 ? cell.Kind : part.Kind;
                    var teachers = part.Professor.Split(',', StringSplitOptions.TrimEntries | StringSplitOptions.RemoveEmptyEntries)
                        .Where(t => t != "Н/Д").ToList();
                    slot.Lessons.Add(new(part.Subject, LessonTypeNormalizer.Parse(kind), kind,
                        teachers, [group.Name], part.Room, part.Note, cell.Text, part.Subject.Length > 0));
                }
                slots.Add(slot);
            }
            pages.Add(new(owner, slots, null));
        }
        return new("постоянное", false, QuestionnaireTargetNormalizer.EmptyTarget, pages);
    }
}
