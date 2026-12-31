using Honeyslop.Data.Repositories;

namespace Honeyslop.Admin.Core.Extensions;

internal static class ClientRepositoryExtensions
{
    extension(IClientDelayRepository repository)
    {
        public async Task<IReadOnlyDictionary<string, int>> FindAllAsync(
            IEnumerable<string> clientIps,
            CancellationToken cancellationToken
        )
        {
            return (
                await repository.GetAnyOfAsync(clientIps.ToHashSet(StringComparer.Ordinal), cancellationToken)
            ).ToDictionary(x => x.ClientIp, x => x.ResponseDelayMilliseconds, StringComparer.Ordinal);
        }
    }

    extension(IClientProbeRepository repository)
    {
        public async Task<IReadOnlyDictionary<string, int>> FindAllAsync(
            IEnumerable<string> clientIps,
            CancellationToken cancellationToken
        )
        {
            return (
                await repository.GetAnyOfAsync(clientIps.ToHashSet(StringComparer.Ordinal), cancellationToken)
            ).ToDictionary(x => x.ClientIp, x => x.DelayMilliseconds, StringComparer.Ordinal);
        }
    }

    extension(IClientFavoriteRepository repository)
    {
        public async Task<bool> AnyAsync(string clientIp, CancellationToken cancellationToken)
        {
            return (await repository.GetAnyOfAsync([clientIp], cancellationToken)).Length > 0;
        }

        public Task<string[]> FindAllAsync(IEnumerable<string> clientIps, CancellationToken cancellationToken)
        {
            return repository.GetAnyOfAsync(clientIps.ToHashSet(StringComparer.Ordinal), cancellationToken);
        }
    }
}
