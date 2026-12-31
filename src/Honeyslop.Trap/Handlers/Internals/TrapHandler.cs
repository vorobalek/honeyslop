using System.Text;
using Honeyslop.Common;
using Honeyslop.Data.Delays;
using Honeyslop.Data.Entities;
using Honeyslop.Data.Enums;
using Honeyslop.Data.Extensions;
using Honeyslop.Data.Honeytokens;
using Honeyslop.Data.Providers;
using Honeyslop.Data.Repositories;
using Honeyslop.Data.Requests;
using Honeyslop.Trap.Caching;
using Honeyslop.Trap.Generation;
using Honeyslop.Trap.Hits;
using Honeyslop.Trap.Monitoring;
using Honeyslop.Trap.Options;
using Honeyslop.Trap.Requests;
using Honeyslop.Trap.Responses;
using Honeyslop.Trap.Settings;
using Microsoft.AspNetCore.Http.Features;
using Microsoft.Extensions.Options;

namespace Honeyslop.Trap.Handlers.Internals;

internal sealed partial class TrapHandler(
    IRequestClassifier requestClassifier,
    IStaticEntry staticEntry,
    IResponseCache responseCache,
    IEntryRepository entryRepository,
    IServerTimeRepository serverTime,
    IEntryWatcher entryWatcher,
    IHitCounter hitCounter,
    ISettingsProvider settingsProvider,
    IClientSettings clientSettings,
    IRequestLog requestLog,
    IGlobalCancellationTokenSource globalCancellationTokenSource,
    IOptions<TrapOptions> options,
    TimeProvider timeProvider,
    ILogger<TrapHandler> logger
) : ITrapHandler
{
    private const int MaxHeaderValueLength = 512;
    private const int MaxLoggedHeaderValueLength = 1024;

    private static readonly string[] SnapshotHeaders =
    [
        "User-Agent",
        "Accept",
        "Accept-Language",
        "Content-Type",
        "Content-Length",
        "Referer",
        "Origin",
        "X-Requested-With",
    ];

    public async Task HandleAsync(HttpContext httpContext)
    {
        var startedAt = timeProvider.GetTimestamp();
        var receivedAt = await serverTime.GetNowAsync(globalCancellationTokenSource.Token);
        var request = httpContext.Request;
        var host = (request.Host.HasValue ? request.Host.Host : string.Empty)
            .ToLowerInvariant()
            .Truncate(Entry.HostMaxLength);
        var target = httpContext.Features.Get<IHttpRequestFeature>()?.RawTarget is { Length: > 0 } rawTarget
            ? rawTarget
            : request.Path.ToUriComponent() + request.QueryString.ToUriComponent();
        var clientIp = ClientIpOf(httpContext);
        string? body = null;
        var outcome = RequestOutcome.Error;
        var status = StatusCodes.Status500InternalServerError;
        long? entryId = null;
        RequestRecord? record = null;
        RequestText? text = null;

        RequestRecord Record()
        {
            return record ??= new RequestRecord
            {
                ReceivedAt = receivedAt,
                ClientIp = clientIp,
                Method = request.Method.Truncate(Entry.MethodMaxLength),
                Host = host,
                Target = target.Truncate(Entry.TargetMaxLength),
                UserAgent = UserAgentOf(request),
                Headers = RenderAllHeaders(request.Headers),
                Cookies = CookiesOf(request)?.Truncate(RequestRecord.CookiesMaxLength),
                Body = body,
                Instance = options.Value.InstanceName.Truncate(Entry.ClaimedByMaxLength),
            };
        }

        void Log(RequestRecord logged, bool isUpdate)
        {
            text ??= new RequestText(host, target, RenderHeaders(request.Headers), CookiesOf(request), body);
            if (isUpdate)
                requestLog.Update(logged, text);
            else
                requestLog.Add(logged, text);
        }

        async Task ServeNoiseAsync(NoiseFile file, CachedResponse? replaced)
        {
            outcome = RequestOutcome.Noise;
            status = StatusCodes.Status200OK;
            entryId = replaced?.EntryId;
            var logged = record is not null;
            var started = Record();
            started.Outcome = RequestOutcome.Noise;
            started.ResponseStatus = status;
            started.EntryId = entryId;
            started.Noise = file.Tier;
            Log(started, logged);
            await HoldAsync(
                httpContext,
                replaced?.Delay,
                startedAt,
                remaining =>
                    NoiseWriter.TrickleAsync(
                        httpContext,
                        file.Path,
                        remaining,
                        timeProvider,
                        httpContext.RequestAborted
                    ),
                () => NoiseWriter.WriteAsync(httpContext, file.Path, httpContext.RequestAborted),
                httpContext.RequestAborted
            );
        }

        void LogWaiting(long waitingFor)
        {
            var waiting = Record();
            waiting.Outcome = RequestOutcome.Waiting;
            waiting.EntryId = waitingFor;
            Log(waiting, false);
        }

        try
        {
            body = await ReadBodyAsync(httpContext);
            var settings = await settingsProvider.GetAsync(httpContext.RequestAborted);
            var noiseEnabled = settings.NoiseEnabled;
            if (
                noiseEnabled
                && FindNoise((await clientSettings.GetAsync(clientIp, httpContext.RequestAborted)).Noise)
                    is { } clientNoise
            )
            {
                await ServeNoiseAsync(clientNoise, null);
                return;
            }

            var classification = requestClassifier.Classify(request.Method, target, settings);
            var isStatic = classification.Kind == ClassificationKind.StaticFile;
            if (
                isStatic
                && noiseEnabled
                && settings.StaticAnswer == StaticAnswer.Noise
                && FindNoise(settings.StaticNoise) is { } staticNoise
            )
            {
                await ServeNoiseAsync(staticNoise, null);
                return;
            }

            var asked =
                classification.Kind == ClassificationKind.Generate
                    ? RequestKey.Create(classification.Method, host, target)
                : isStatic && settings is { StaticAnswer: StaticAnswer.Entry, StaticEntryId: { } staticEntryId }
                    ? await staticEntry.FindKeyAsync(staticEntryId, httpContext.RequestAborted)
                : null;
            (outcome, var response, var entryNoise) = asked is not null
                ? await HandleGeneratedAsync(httpContext, asked, body, receivedAt, noiseEnabled, LogWaiting)
                : (
                    RequestOutcome.Static,
                    isStatic
                        ? StaticResponses.WithStatus(settings.StaticStatus)
                        : StaticResponses.For(classification.Kind),
                    null
                );
            if (entryNoise is not null)
            {
                await ServeNoiseAsync(entryNoise, response);
                return;
            }

            status = response.Status;
            entryId = response.EntryId > 0 ? response.EntryId : null;
            if (outcome is RequestOutcome.Hit or RequestOutcome.Generated)
                await HoldAsync(
                    httpContext,
                    response.Delay,
                    startedAt,
                    remaining =>
                        ResponseWriter.TrickleAsync(
                            httpContext,
                            response,
                            remaining,
                            timeProvider,
                            httpContext.RequestAborted
                        ),
                    () => ResponseWriter.WriteAsync(httpContext, response, httpContext.RequestAborted),
                    httpContext.RequestAborted
                );
            else
                await ResponseWriter.WriteAsync(httpContext, response, httpContext.RequestAborted);
        }
        catch (Exception exception)
            when (exception is OperationCanceledException or IOException
                && httpContext.RequestAborted.IsCancellationRequested
            )
        {
            outcome = outcome == RequestOutcome.Noise ? RequestOutcome.Noise : RequestOutcome.Abandoned;
            status = RequestRecord.ClientClosedRequest;
        }
        finally
        {
            var elapsed = timeProvider.GetElapsedTime(startedAt);
            var elapsedMs = (int)elapsed.TotalMilliseconds;
            var outcomeLabel = outcome.ToString().ToLowerInvariant();
            TrapMetrics.Requests.WithLabels(outcomeLabel).Inc();
            TrapMetrics.RequestDuration.WithLabels(outcomeLabel).Observe(elapsed.TotalSeconds);
            LogRequest(logger, outcome, request.Method, host, target, status, elapsedMs, clientIp);
            var loggedWhileWaiting = record is not null;
            var final = Record();
            final.Outcome = outcome;
            final.ResponseStatus = status;
            final.EntryId = entryId ?? final.EntryId;
            final.DurationMs = elapsedMs;
            final.ResponseStarted =
                status == RequestRecord.ClientClosedRequest ? httpContext.Response.HasStarted : null;
            Log(final, loggedWhileWaiting);
        }
    }

    private async Task<(RequestOutcome Outcome, CachedResponse Response, NoiseFile? Noise)> HandleGeneratedAsync(
        HttpContext httpContext,
        EntryKey key,
        string? body,
        DateTimeOffset receivedAt,
        bool noiseEnabled,
        Action<long> onWaiting
    )
    {
        (RequestOutcome, CachedResponse, NoiseFile?) Hit(CachedResponse response)
        {
            return (RequestOutcome.Hit, response, noiseEnabled ? FindNoise(response.Noise) : null);
        }

        var cancellationToken = httpContext.RequestAborted;
        var cacheVersion = responseCache.Version;
        if (responseCache.TryGet(key, out var cached))
        {
            hitCounter.Add(cached.EntryId, receivedAt);
            return Hit(cached);
        }

        var entry = await entryRepository.GetByKeyHashOrDefaultAsync(key.Hash, cancellationToken);
        if (entry is { Status: EntryStatus.Ready })
            return Hit(await ServeReadyAsync(key, entry, receivedAt, cacheVersion, cancellationToken));
        if (noiseEnabled && entry is not null && FindNoise(entry.Noise) is { } noise)
            return (RequestOutcome.Noise, CachedResponse.From(entry), noise);

        var settings = await settingsProvider.GetAsync(cancellationToken);
        var request = key as RequestKey;
        if (entry is null && request is null)
            return (RequestOutcome.Static, StaticResponses.WithStatus(settings.StaticStatus), null);
        if (!settings.GenerationEnabled)
            return (RequestOutcome.Fallback, StaticResponses.NotFound, null);

        if (entry is not null)
            await entryRepository.TouchRequestedAsync(entry.Id, receivedAt, globalCancellationTokenSource.Token);
        entry ??= await EnqueueAsync(httpContext, request!, body, receivedAt);
        if (entry is { Status: EntryStatus.Ready })
            return Hit(await ServeReadyAsync(key, entry, receivedAt, cacheVersion, cancellationToken));
        if (entry is null)
            return (RequestOutcome.Fallback, StaticResponses.NotFound, null);
        if (entry is { Status: EntryStatus.Failed, Exhausted: true })
            return (RequestOutcome.Fallback, StaticResponses.NotFound, null);

        onWaiting(entry.Id);
        var generated = await entryWatcher.WaitAsync(entry.Id, settings.GenerationWait, cancellationToken);
        if (generated is null)
            return (RequestOutcome.Fallback, StaticResponses.NotFound, null);

        generated = generated with { Delay = CachedResponse.DelayOf(entry), Noise = entry.Noise };
        responseCache.Set(key, generated, cacheVersion);
        hitCounter.Add(generated.EntryId, await serverTime.GetNowAsync(globalCancellationTokenSource.Token));
        return (RequestOutcome.Generated, generated, null);
    }

    private NoiseFile? FindNoise(NoiseTier? tier)
    {
        if (tier is not { } chosen)
            return null;
        var path = Path.Combine(options.Value.NoiseDirectory, $"noise{(int)chosen}");
        if (File.Exists(path))
            return new NoiseFile(chosen, path);
        LogNoiseMissing(logger, path);
        return null;
    }

    private async Task HoldAsync(
        HttpContext httpContext,
        TimeSpan? entryDelay,
        long startedAt,
        Func<TimeSpan, Task> trickle,
        Func<Task> write,
        CancellationToken cancellationToken
    )
    {
        var settings = await settingsProvider.GetAsync(cancellationToken);
        var client = await clientSettings.GetAsync(ClientIpOf(httpContext), cancellationToken);
        var learning = settings.AutoDelayEnabled;
        var (delay, source) =
            client.ManualDelay is { } manual ? (manual, "manual")
            : learning && client.LearnedDelay is { } learned ? (learned, "learned")
            : learning
                ? (
                    TimeSpan.FromMilliseconds(
                        DelayLearner.Middle(settings.AutoDelayMinMilliseconds, settings.AutoDelayMaxMilliseconds)
                    ),
                    "start"
                )
            : entryDelay is { } entry ? (entry, "entry")
            : (
                settings.ResponseDelayMilliseconds is { } milliseconds
                    ? TimeSpan.FromMilliseconds(milliseconds)
                    : options.Value.ResponseDelay,
                "default"
            );
        TrapMetrics.ResponseDelays.WithLabels(source).Inc();
        var remaining = delay - timeProvider.GetElapsedTime(startedAt);
        if (learning)
        {
            await trickle(remaining);
            return;
        }

        if (remaining > TimeSpan.Zero)
            await Task.Delay(remaining, timeProvider, cancellationToken);
        await write();
    }

    private async Task<CachedResponse> ServeReadyAsync(
        EntryKey key,
        Entry entry,
        DateTimeOffset servedAt,
        long cacheVersion,
        CancellationToken cancellationToken
    )
    {
        var ready = CachedResponse.From(entry);
        responseCache.Set(key, ready, cacheVersion);
        var keepUnused = (await settingsProvider.GetAsync(cancellationToken)).KeepUnused;
        if (entry.IsHitUrgent(servedAt, keepUnused))
            await entryRepository.AddHitsAsync(entry.Id, 1, servedAt, globalCancellationTokenSource.Token);
        else
            hitCounter.Add(ready.EntryId, servedAt);
        return ready;
    }

    private async Task<Entry?> EnqueueAsync(HttpContext httpContext, RequestKey key, string? body, DateTimeOffset now)
    {
        var cancellationToken = globalCancellationTokenSource.Token;
        var queued = new Entry
        {
            KeyHash = key.Hash,
            Method = key.Method,
            Host = key.Host,
            Target = key.Target,
            Status = EntryStatus.Pending,
            ClientIp = ClientIpOf(httpContext),
            UserAgent = UserAgentOf(httpContext.Request),
            RequestHeaders = RenderSnapshotHeaders(httpContext.Request.Headers),
            RequestBody = body,
            CreatedAt = now,
            UpdatedAt = now,
            RequestedAt = now,
        };
        if (!await entryRepository.TryAddAsync(queued, cancellationToken))
            return await entryRepository.GetByKeyHashOrDefaultAsync(key.Hash, cancellationToken);

        return queued;
    }

    private static string ClientIpOf(HttpContext httpContext)
    {
        return httpContext.Connection.RemoteIpAddress is { } address
            ? ClientAddress.Of(address).Truncate(Entry.ClientIpMaxLength)
            : string.Empty;
    }

    private static string? UserAgentOf(HttpRequest request)
    {
        return request.Headers.UserAgent is { Count: > 0 } userAgent
            ? userAgent.ToString().Truncate(Entry.UserAgentMaxLength)
            : null;
    }

    private static string? CookiesOf(HttpRequest request)
    {
        return request.Headers.Cookie is { Count: > 0 } cookies ? string.Join("; ", cookies.AsEnumerable()) : null;
    }

    private static string? RenderSnapshotHeaders(IHeaderDictionary headers)
    {
        var builder = new StringBuilder();
        foreach (var name in SnapshotHeaders)
            if (headers.TryGetValue(name, out var value) && !string.IsNullOrWhiteSpace(value))
                builder
                    .Append(name)
                    .Append(": ")
                    .Append(value.ToString().ReplaceLineEndings(" ").Truncate(MaxHeaderValueLength))
                    .Append('\n');
        return builder.Length > 0 ? builder.ToString() : null;
    }

    private static string RenderHeaders(IHeaderDictionary headers)
    {
        return string.Join(
            '\n',
            headers
                .Where(x => !x.Key.Equals("Cookie", StringComparison.OrdinalIgnoreCase))
                .Select(x => $"{x.Key}: {x.Value}")
        );
    }

    private static string? RenderAllHeaders(IHeaderDictionary headers)
    {
        var builder = new StringBuilder();
        foreach (var (name, values) in headers)
        {
            var value = name.Equals("Cookie", StringComparison.OrdinalIgnoreCase)
                ? string.Join(
                    "; ",
                    values
                        .SelectMany(x =>
                            (x ?? string.Empty).Split(
                                ';',
                                StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries
                            )
                        )
                        .Select(x => x.Split('=', 2)[0] + "=…")
                )
                : values.ToString();
            builder
                .Append(name)
                .Append(": ")
                .Append(value.ReplaceLineEndings(" ").Truncate(MaxLoggedHeaderValueLength))
                .Append('\n');
            if (builder.Length >= RequestRecord.HeadersMaxLength)
                break;
        }

        return builder.Length > 0 ? builder.ToString().Truncate(RequestRecord.HeadersMaxLength) : null;
    }

    private async Task<string?> ReadBodyAsync(HttpContext httpContext)
    {
        var request = httpContext.Request;
        if (
            HttpMethods.IsGet(request.Method)
            || HttpMethods.IsHead(request.Method)
            || options.Value.MaxRequestBodyBytes <= 0
        )
            return null;

        using var timeout = CancellationTokenSource.CreateLinkedTokenSource(httpContext.RequestAborted);
        timeout.CancelAfter(TimeSpan.FromSeconds(5));
        var buffer = new byte[options.Value.MaxRequestBodyBytes];
        try
        {
            var read = await request.Body.ReadAtLeastAsync(buffer, buffer.Length, false, timeout.Token);
            return read > 0 ? Encoding.UTF8.GetString(buffer, 0, read).Replace("\0", string.Empty) : null;
        }
        catch (Exception exception)
            when (exception is OperationCanceledException or IOException or BadHttpRequestException)
        {
            return null;
        }
    }

    [LoggerMessage(LogLevel.Warning, "Noise file {path} is missing, answering as usual")]
    static partial void LogNoiseMissing(ILogger<TrapHandler> logger, string path);

    [LoggerMessage(
        LogLevel.Information,
        "{outcome} {method} {host}{target} -> {status} in {elapsedMs}ms from {clientIp}"
    )]
    static partial void LogRequest(
        ILogger<TrapHandler> logger,
        RequestOutcome outcome,
        string method,
        string host,
        string target,
        int status,
        int elapsedMs,
        string clientIp
    );
}
