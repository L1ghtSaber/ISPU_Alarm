using ISPU_Alarm.LayerBusinessLogic.Models;

namespace ISPU_Alarm.LayerBusinessLogic.Interfaces;

public interface IWeekDayRepository
{
    Task<List<WeekDay>> GetWeekDaysAsync();
}