namespace HelpDesk.Application.Common.Interfaces;

public interface IAppCache
{
    Task<T> GetOrCreateAsync<T>(string group, string key, TimeSpan duration, Func<Task<T>> factory);
    void Invalidate(params string[] groups);
}
