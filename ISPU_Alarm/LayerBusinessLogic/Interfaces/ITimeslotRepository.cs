using ISPU_Alarm.LayerBusinessLogic.Models;

namespace ISPU_Alarm.LayerBusinessLogic.Interfaces;

public interface ITimeslotRepository
{
    Task<List<Timeslot>> GetTimeslotsAsync();
}