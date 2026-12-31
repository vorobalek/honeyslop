using Honeyslop.Common;
using Honeyslop.Data.Enums;

namespace Honeyslop.Admin.Core.Contracts;

// How answers are served, for entries and for clients alike. What is not given stays as it is, and so does everything by default.
public readonly record struct ServingChange(Optional<int?> DelayMilliseconds, Optional<NoiseTier?> Noise)
{
    public static ServingChange Delay(int? milliseconds)
    {
        return new ServingChange(new Optional<int?>(true, milliseconds), default);
    }

    public static ServingChange WithNoise(NoiseTier? tier)
    {
        return new ServingChange(default, new Optional<NoiseTier?>(true, tier));
    }
}
