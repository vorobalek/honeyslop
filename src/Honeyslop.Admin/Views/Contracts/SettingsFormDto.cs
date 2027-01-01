using Honeyslop.Data.Enums;

namespace Honeyslop.Admin.Views.Contracts;

public sealed record SettingsFormDto(
    long CacheTtlSeconds,
    long KeepUnusedSeconds,
    bool GenerationEnabled,
    long RequestRetentionSeconds,
    long GenerationWaitSeconds,
    bool AllowRefusals,
    long ClaimTimeoutSeconds,
    long RetryFailedSeconds,
    long GenerationTimeLimitSeconds,
    bool PublicView,
    string? UserAgent,
    int? ResponseDelayMilliseconds,
    bool AutoDelayEnabled,
    int AutoDelayMinMilliseconds,
    int AutoDelayMaxMilliseconds,
    bool NoiseEnabled,
    bool AutoHoneytokensEnabled,
    int AutoHoneytokenMinLength,
    int AutoHoneytokenMaxLength,
    string? StaticExtensions,
    string? StaticPattern,
    StaticAnswer StaticAnswer,
    int StaticStatus,
    long? StaticEntryId,
    NoiseTier StaticNoise
);
