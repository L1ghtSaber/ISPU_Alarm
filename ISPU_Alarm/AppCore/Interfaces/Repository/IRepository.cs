namespace ISPU_Alarm.AppCore.Interfaces.Repository;

public interface IRepository<T> : IRepository<T, int> where T : class
{
}

public interface IRepository<T, TKey> where T : class where TKey : notnull
{
    // список предназначен для чтения, изменения его элементов сами не сохраняются
    Task<List<T>> GetListAsync();

    // изменения найденного объекта сохраняются через SaveAsync той же единицы работы
    // до первого SaveAsync вызывать UpdateAsync для него не требуется
    Task<T?> GetItemAsync(TKey id);

    Task CreateAsync(T item);
    Task UpdateAsync(T item);
    Task DeleteAsync(TKey id);
}
