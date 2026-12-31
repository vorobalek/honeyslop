namespace Honeyslop.Data.Repositories;

public interface IClientFavoriteRepository
{
    Task<string[]> GetAllAsync(CancellationToken cancellationToken);
    Task<string[]> GetAnyOfAsync(IReadOnlyCollection<string> clientIps, CancellationToken cancellationToken);
    Task AddAsync(string clientIp, string? addedBy, DateTimeOffset now, CancellationToken cancellationToken);
    Task RemoveAsync(string clientIp, CancellationToken cancellationToken);
}
