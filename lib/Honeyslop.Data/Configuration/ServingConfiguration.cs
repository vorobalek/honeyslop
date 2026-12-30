using Honeyslop.Common;
using Honeyslop.Data.Entities;
using Honeyslop.Data.Requests;

namespace Honeyslop.Data.Configuration;

// The trap serves by these and the admin checks and shows by them, so both must get the same values.
public static class ServingConfiguration
{
    private static readonly int MaxTargetLength = "MAX_TARGET_LENGTH"
        .GetEnvironmentValueWithFallback(RequestRules.DefaultMaxTargetLength);

    private static readonly string? StaticPattern = "STATIC_PATTERN"
        .EnvironmentValue;

    private static readonly string? StaticExtensions = "STATIC_EXTENSIONS"
        .EnvironmentValue;

    public static readonly int ResponseDelayMilliseconds = Math.Clamp(
        "RESPONSE_DELAY_MILLISECONDS".GetEnvironmentValueWithFallback(0),
        0,
        Entry.ResponseDelayMaxMilliseconds);

    public static void Apply(RequestRules rules)
    {
        rules.Apply(MaxTargetLength, StaticExtensions, StaticPattern);
    }
}
