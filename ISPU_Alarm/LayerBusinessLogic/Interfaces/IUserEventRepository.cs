using ISPU_Alarm.LayerBusinessLogic.Models;

namespace ISPU_Alarm.LayerBusinessLogic.Interfaces;

public interface IUserEventRepository
{
    Task<UserEvent> AddAsync(UserEvent userEvent);
    Task DeleteAsync(int id);
    Task<UserEvent?> FindAsync(int id);
}