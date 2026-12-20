namespace ISPU_Alarm.AppCore.Interfaces.DTO;

public sealed record SemesterDto(int Id, int StartYear, int Term,
    DateOnly StartsOn, DateOnly EndsBefore, bool CanDownload);

public sealed record DownloadSemestersDto(int? SelectedId, int? CurrentId, List<SemesterDto> Items);
