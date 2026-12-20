using ISPU_Alarm.AppCore.DomainModel;
using ISPU_Alarm.AppCore.Interfaces.Repository;
using ISPU_Alarm.AppCore.Interfaces.DTO;

namespace ISPU_Alarm.BLL.Services;

internal static class SemesterCalendar
{
    internal static async Task<int?> SelectedAsync(IScheduleViewRepository view)
    {
        var state = await view.GetAsync();
        if (state.SemesterId.HasValue) return state.SemesterId;
        var today = DateOnly.FromDateTime(DateTime.Today);
        return (await view.GetSemestersAsync()).SingleOrDefault(s => Describe(s, today).CanDownload)?.Id;
    }

    internal static (int Year, int Term) ForDownload(DateOnly basis, DateOnly today)
    {
        if (basis.Month is 7 or 8)
            throw new InvalidOperationException("Нельзя определить учебный семестр по летней дате.");
        var (year, term) = Identify(basis);
        var period = Describe(new Semester { StartYear = year, Term = term }, today);
        var next = today.Month is >= 2 and <= 8
            ? new DateOnly(today.Year, 9, 1)
            : new DateOnly(today.Month == 1 ? today.Year : today.Year + 1, 2, 1);
        if (!period.CanDownload && period.StartsOn != next)
            throw new InvalidOperationException("Сайт вернул расписание вне текущего или следующего семестра.");
        return (year, term);
    }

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
