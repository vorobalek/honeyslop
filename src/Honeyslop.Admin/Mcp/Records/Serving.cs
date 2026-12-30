using Honeyslop.Admin.Core.Services;
using Honeyslop.Data.Entities;
using Honeyslop.Data.Enums;
using ModelContextProtocol;

namespace Honeyslop.Admin.Mcp.Records;

internal static class Serving
{
    // The services refuse these too, but one value at a time: by then the values before it are already written.
    public static async Task EnsureAllowedAsync(ISettingsService settingsService, Optional<int?> delayMs, Optional<NoiseTier?> noise, CancellationToken cancellationToken)
    {
        if (delayMs.Value is < 0 or > Entry.ResponseDelayMaxMilliseconds)
            throw new McpException($"delayMs must be from 0 to {Entry.ResponseDelayMaxMilliseconds}. Nothing was changed.");
        if (noise.Value is not null && !(await settingsService.GetAsync(cancellationToken)).Settings.NoiseEnabled)
            throw new McpException("noise needs noiseEnabled in settings, which is off. Nothing was changed.");
    }
}
