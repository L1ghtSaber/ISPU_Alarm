using ISPU_Alarm.AppCore.DomainModel;
using ISPU_Alarm.AppCore.Interfaces.DTO;

namespace ISPU_Alarm.BLL.Services;

internal static class SemesterCalendar
{
    internal static (int Year, int Term) Identify(DateOnly date)
        => date.Month switch
        {
            >= 9 => (date.Year, 1),
            1 => (date.Year - 1, 1),
            _ => (date.Year - 1, 2)
        };

    public static SemesterDto Describe(Semester semester, DateOnly today)
    {
        int year = semester.StartYear;
        var february = new DateOnly(year + 1, 2, 1);
        var (start, end) = semester.Term switch
        {
            1 => (new DateOnly(year, 9, 1), february),
            2 => (february, new DateOnly(year + 1, 7, 1)),
            _ => throw new ArgumentException("Неверный номер семестра.")
        };
        return new(semester.Id, year, semester.Term, start, end, today >= start && today < end);
    }
}
