using ISPU_Alarm.LayerBusinessLogic.Models;

namespace ISPU_Alarm.LayerBusinessLogic.Interfaces;

public interface IClassroomRepository
{
    Task<List<Classroom>> GetClassroomsAsync();
}