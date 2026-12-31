using Honeyslop.Common;
using Honeyslop.Data.Enums;

namespace Honeyslop.Data.Repositories;

public interface IClientSettingsRepository
{
    // All of them or none.
    Task SetAsync(
        string clientIp,
        Optional<int?> delayMilliseconds,
        Optional<NoiseTier?> noise,
        bool? favorite,
        string? changedBy,
        DateTimeOffset now,
        CancellationToken cancellationToken
    );
}
