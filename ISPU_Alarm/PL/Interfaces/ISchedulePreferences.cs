using ISPU_Alarm.AppCore.Interfaces.DTO;

namespace ISPU_Alarm.PL.Interfaces;

public sealed record ScheduleChoice(bool Mine, bool Teacher, ScheduleOwnerDto? Owner, string? Type, string Caption);
public sealed record ScheduleSelection(int Days, ScheduleChoice[] Layers);

public interface ISchedulePreferences
{
    ScheduleSelection? Read(bool teacher, string name, int? semester);
    void Save(bool teacher, string name, int? semester, ScheduleSelection selection);
}
