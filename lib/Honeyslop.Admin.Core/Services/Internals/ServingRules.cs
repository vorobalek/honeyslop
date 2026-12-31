using Honeyslop.Admin.Core.Contracts;
using Honeyslop.Data.Entities;
using Honeyslop.Data.Repositories;

namespace Honeyslop.Admin.Core.Services.Internals;

internal static class ServingRules
{
    // Everything is checked before anything is written.
    public static async Task CheckAsync(
        this ServingChange change,
        Dictionary<string, string> errors,
        ISettingsRepository settingsRepository,
        CancellationToken cancellationToken
    )
    {
        if (change.DelayMilliseconds.Value is < 0 or > Entry.ResponseDelayMaxMilliseconds)
            errors[nameof(Entry.ResponseDelayMilliseconds)] =
                $"Must be from 0 to {Entry.ResponseDelayMaxMilliseconds} milliseconds.";
        if (change.Noise.Value is not { } tier)
            return;
        if (!Enum.IsDefined(tier))
            errors[nameof(Entry.Noise)] = "Must be tier 1, 2 or 3.";
        else if (!(await settingsRepository.GetAsync(null, cancellationToken)).Honeyslop.NoiseEnabled)
            errors[nameof(Entry.Noise)] = "Noise defence is off in the settings.";
    }
}
