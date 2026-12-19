namespace ISPU_Alarm.AppCore.Interfaces.DTO;

public sealed record SemesterDto(int Id, int StartYear, int Term,
    DateOnly StartsOn, DateOnly EndsBefore, bool CanDownload);
