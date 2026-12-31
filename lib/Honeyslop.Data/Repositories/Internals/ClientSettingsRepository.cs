using Honeyslop.Common;
using Honeyslop.Data.Enums;

namespace Honeyslop.Data.Repositories.Internals;

internal sealed class ClientSettingsRepository(
    ApplicationDbContext dbContext,
    IClientDelayRepository delays,
    IClientNoiseRepository noises,
    IClientFavoriteRepository favorites
) : IClientSettingsRepository
{
    public async Task SetAsync(
        string clientIp,
        Optional<int?> delayMilliseconds,
        Optional<NoiseTier?> noise,
        bool? favorite,
        string? changedBy,
        DateTimeOffset now,
        CancellationToken cancellationToken
    )
    {
        await using var transaction = await dbContext.Database.BeginTransactionAsync(cancellationToken);
        if (delayMilliseconds.Given)
            await delays.SetAsync(clientIp, delayMilliseconds.Value, changedBy, now, cancellationToken);
        if (noise.Given)
            await noises.SetAsync(clientIp, noise.Value, changedBy, now, cancellationToken);
        if (favorite is true)
            await favorites.AddAsync(clientIp, changedBy, now, cancellationToken);
        else if (favorite is false)
            await favorites.RemoveAsync(clientIp, cancellationToken);
        await transaction.CommitAsync(cancellationToken);
    }
}
