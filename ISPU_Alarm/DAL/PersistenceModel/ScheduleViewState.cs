namespace ISPU_Alarm.DAL.PersistenceModel;

internal sealed class ScheduleViewState
{
    public int Id { get; set; }
    public int? LastAcademicUnitId { get; set; }
    public int? LastTeacherId { get; set; }
    public int? SemesterId { get; set; }
}
