using Honeyslop.Common;
using Honeyslop.Data.Entities;
using Microsoft.EntityFrameworkCore;

namespace Honeyslop.Data.Repositories.Internals;

internal sealed class ClientFavoriteRepository(ApplicationDbContext dbContext) : IClientFavoriteRepository
{
    public Task<string[]> GetAllAsync(CancellationToken cancellationToken)
    {
        return dbContext
            .ClientFavorites
            .Select(x => x.ClientIp)
            .ToArrayAsync(cancellationToken);
    }

    public Task<string[]> GetAnyOfAsync(IReadOnlyCollection<string> clientIps, CancellationToken cancellationToken)
    {
        return dbContext
            .ClientFavorites
            .Where(x => clientIps.Contains(x.ClientIp))
            .Select(x => x.ClientIp)
            .ToArrayAsync(cancellationToken);
    }

    public Task AddAsync(string clientIp, string? addedBy, DateTimeOffset now, CancellationToken cancellationToken)
    {
        var adder = addedBy?.Truncate(Entry.ChangedByMaxLength);
        return dbContext
            .Database
            .ExecuteSqlAsync(
                $"""
                 insert into public.client_favorite (client_ip, added_by, added_at)
                 values ({clientIp}, {adder}, {now})
                 on conflict (client_ip) do nothing
                 """,
                cancellationToken);
    }

    public Task RemoveAsync(string clientIp, CancellationToken cancellationToken)
    {
        return dbContext
            .ClientFavorites
            .Where(x => x.ClientIp == clientIp)
            .ExecuteDeleteAsync(cancellationToken);
    }
}