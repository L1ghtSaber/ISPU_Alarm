namespace ISPU_Alarm.AppCore.Interfaces.Repository;

public interface IRepository<T> where T : class
{
    Task<List<T>> GetListAsync();
    Task<T?> GetItemAsync(int id);
    Task CreateAsync(T item);
    Task UpdateAsync(T item);
    Task DeleteAsync(int id);
}
