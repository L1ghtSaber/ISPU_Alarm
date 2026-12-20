namespace ISPU_Alarm.DAL.ApiClients;

internal static class ScheduleSite
{
    internal const string Url = "http://schedule.ispu.ru/";
    internal const string Prefix = "ctl00$ContentPlaceHolder1$";
}

internal record Slot(int Week, int Day, int Number, string Text, string Kind, int RowSpan, bool IsContinuation);
internal record ScheduleGroup(string Faculty, string Year, string Group, string Subgroup, List<Slot> Slots)
{
    public string Name
    {
        get
        {
            string subgroup = Subgroup.All(c => c is 'x' or 'х')
                ? Subgroup.Replace('x', 'х')
                : Subgroup;
            char last = Group.LastOrDefault();
            bool brackets = subgroup.Length > 0 &&
                ((char.IsLetter(last) && subgroup.All(char.IsLetter)) ||
                 (char.IsDigit(last) && subgroup.All(char.IsDigit)));

            return brackets ? $"{Year}-{Group}({subgroup})" : $"{Year}-{Group}{subgroup}";
        }
    }

    public ISPU_Alarm.AppCore.Interfaces.DTO.SchedulePeriodDto? Period { get; init; }
    public string ExternalId { get; init; } = "";
}
