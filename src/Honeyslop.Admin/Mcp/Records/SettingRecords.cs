using Honeyslop.Admin.Core.Contracts;
using Honeyslop.Admin.Core.Services;
using Honeyslop.Data.Contracts;
using Honeyslop.Data.Enums;

namespace Honeyslop.Admin.Mcp.Records;

public sealed class SettingRecords(ISettingsService settingsService) : IRecords
{
    internal const string About =
        """
        settings: get shows names and values. Seconds, 0 is never
         staticAnswer Status|Entry|Noise answers static files with staticStatus, staticEntryId or staticNoise; staticPattern, a regex, overrides staticExtensions
         autoDelayEnabled learns how long each client waits and answers just before it leaves, within autoDelayMinMs-autoDelayMaxMs; delayMs is for the rest. senderName signs your reports
        """;

    public RecordKind Kind => RecordKind.Settings;
    public string Reference => About;

    public async Task<object> GetAsync(RecordQuery query, CancellationToken cancellationToken)
    {
        var settings = await settingsService.GetAsync(cancellationToken);
        return new
        {
            Settings = Show(settings),
            Defaults = new
            {
                UserAgent = settings.DefaultUserAgent,
                DelayMs = settings.DefaultResponseDelayMilliseconds,
                StaticExtensions = settings.DefaultStaticExtensions,
                StaticPattern = settings.DefaultStaticPattern,
                SenderName = settings.DefaultSenderName
            }
        };
    }

    public async Task<object> SetAsync(RecordChange change, CancellationToken cancellationToken)
    {
        var values = RecordJson.Read<Values>(change.Values, "values");
        if (change.Ids.Length > 0 || change.Filter is not null || change.Values.Count == 0)
            throw new MalformedCallException("Settings take only values, without ids or filter.");
        MaintenanceResultDto? maintenance = null;
        if (change.Values.Any(x => !x.Key.Equals(nameof(values.SenderName), StringComparison.OrdinalIgnoreCase)))
        {
            var saved = await settingsService.SaveAsync(values.Over((await settingsService.GetAsync(cancellationToken)).Settings), cancellationToken);
            RecordJson.EnsureDone(saved.Errors);
            maintenance = saved.Maintenance;
        }

        if (values.SenderName.Given)
            await settingsService.SavePersonalAsync(values.SenderName.Value, cancellationToken);
        var given = change.Values.Select(x => x.Key).ToHashSet(StringComparer.OrdinalIgnoreCase);
        return new
        {
            Saved = Show(await settingsService.GetAsync(cancellationToken)).Where(x => given.Contains(x.Key)).ToDictionary(),
            // What saving expired and deleted right away.
            Maintenance = maintenance is { Expired: 0, Unused: 0, Pruned: 0, Deleted: 0 } ? null : maintenance
        };
    }

    private static Dictionary<string, object?> Show(SettingsDto view)
    {
        var settings = view.Settings;
        return new Dictionary<string, object?>
        {
            ["cacheTtlSeconds"] = Seconds(settings.CacheTtl),
            ["keepUnusedSeconds"] = Seconds(settings.KeepUnused),
            ["requestRetentionSeconds"] = Seconds(settings.RequestRetention),
            ["generationEnabled"] = settings.GenerationEnabled,
            ["generationWaitSeconds"] = Seconds(settings.GenerationWait),
            ["generationTimeLimitSeconds"] = Seconds(settings.GenerationTimeLimit),
            ["claimTimeoutSeconds"] = Seconds(settings.ClaimTimeout),
            ["retryFailedSeconds"] = Seconds(settings.RetryFailedAfter),
            ["allowRefusals"] = settings.AllowRefusals,
            ["publicView"] = settings.PublicView,
            ["userAgent"] = settings.UserAgent,
            ["delayMs"] = settings.ResponseDelayMilliseconds,
            ["autoDelayEnabled"] = settings.AutoDelayEnabled,
            ["autoDelayMinMs"] = settings.AutoDelayMinMilliseconds,
            ["autoDelayMaxMs"] = settings.AutoDelayMaxMilliseconds,
            ["noiseEnabled"] = settings.NoiseEnabled,
            ["staticExtensions"] = settings.StaticExtensions,
            ["staticPattern"] = settings.StaticPattern,
            ["staticAnswer"] = settings.StaticAnswer,
            ["staticStatus"] = settings.StaticStatus,
            ["staticEntryId"] = settings.StaticEntryId,
            ["staticNoise"] = settings.StaticNoise,
            ["senderName"] = view.PersonalSenderName
        };
    }

    private static long Seconds(TimeSpan time)
    {
        return (long)time.TotalSeconds;
    }

    internal sealed record Values
    {
        private static readonly HoneyslopSettings Default = HoneyslopSettings.Default;

        public Optional<long?> CacheTtlSeconds { get; init; }
        public Optional<long?> KeepUnusedSeconds { get; init; }
        public Optional<long?> RequestRetentionSeconds { get; init; }
        public Optional<bool?> GenerationEnabled { get; init; }
        public Optional<long?> GenerationWaitSeconds { get; init; }
        public Optional<long?> GenerationTimeLimitSeconds { get; init; }
        public Optional<long?> ClaimTimeoutSeconds { get; init; }
        public Optional<long?> RetryFailedSeconds { get; init; }
        public Optional<bool?> AllowRefusals { get; init; }
        public Optional<bool?> PublicView { get; init; }
        public Optional<string> UserAgent { get; init; }
        public Optional<int?> DelayMs { get; init; }
        public Optional<bool?> AutoDelayEnabled { get; init; }
        public Optional<int?> AutoDelayMinMs { get; init; }
        public Optional<int?> AutoDelayMaxMs { get; init; }
        public Optional<bool?> NoiseEnabled { get; init; }
        public Optional<string> StaticExtensions { get; init; }
        public Optional<string> StaticPattern { get; init; }
        public Optional<StaticAnswer?> StaticAnswer { get; init; }
        public Optional<int?> StaticStatus { get; init; }
        public Optional<long?> StaticEntryId { get; init; }
        public Optional<NoiseTier?> StaticNoise { get; init; }
        public Optional<string> SenderName { get; init; }

        public HoneyslopSettings Over(HoneyslopSettings current)
        {
            return current with
            {
                CacheTtl = Time(CacheTtlSeconds, current.CacheTtl, Default.CacheTtl),
                KeepUnused = Time(KeepUnusedSeconds, current.KeepUnused, Default.KeepUnused),
                RequestRetention = Time(RequestRetentionSeconds, current.RequestRetention, Default.RequestRetention),
                GenerationEnabled = GenerationEnabled.Or(current.GenerationEnabled) ?? Default.GenerationEnabled,
                GenerationWait = Time(GenerationWaitSeconds, current.GenerationWait, Default.GenerationWait),
                GenerationTimeLimit = Time(GenerationTimeLimitSeconds, current.GenerationTimeLimit, Default.GenerationTimeLimit),
                ClaimTimeout = Time(ClaimTimeoutSeconds, current.ClaimTimeout, Default.ClaimTimeout),
                RetryFailedAfter = Time(RetryFailedSeconds, current.RetryFailedAfter, Default.RetryFailedAfter),
                AllowRefusals = AllowRefusals.Or(current.AllowRefusals) ?? Default.AllowRefusals,
                PublicView = PublicView.Or(current.PublicView) ?? Default.PublicView,
                UserAgent = UserAgent.Or(current.UserAgent),
                ResponseDelayMilliseconds = DelayMs.Or(current.ResponseDelayMilliseconds),
                AutoDelayEnabled = AutoDelayEnabled.Or(current.AutoDelayEnabled) ?? Default.AutoDelayEnabled,
                AutoDelayMinMilliseconds = AutoDelayMinMs.Or(current.AutoDelayMinMilliseconds) ?? Default.AutoDelayMinMilliseconds,
                AutoDelayMaxMilliseconds = AutoDelayMaxMs.Or(current.AutoDelayMaxMilliseconds) ?? Default.AutoDelayMaxMilliseconds,
                NoiseEnabled = NoiseEnabled.Or(current.NoiseEnabled) ?? Default.NoiseEnabled,
                StaticExtensions = StaticExtensions.Or(current.StaticExtensions),
                StaticPattern = StaticPattern.Or(current.StaticPattern),
                StaticAnswer = StaticAnswer.Or(current.StaticAnswer) ?? Default.StaticAnswer,
                StaticStatus = StaticStatus.Or(current.StaticStatus) ?? Default.StaticStatus,
                StaticEntryId = StaticEntryId.Or(current.StaticEntryId),
                StaticNoise = StaticNoise.Or(current.StaticNoise) ?? Default.StaticNoise
            };
        }

        private static TimeSpan Time(Optional<long?> seconds, TimeSpan current, TimeSpan fallback)
        {
            return !seconds.Given ? current : seconds.Value is { } value ? TimeSpan.FromSeconds(value) : fallback;
        }
    }
}
