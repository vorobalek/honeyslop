using Honeyslop.Common.Serializers;
using Honeyslop.Data.Contracts;
using Honeyslop.Data.Entities;
using Honeyslop.Data.Enums;
using Honeyslop.Data.Providers;
using Honeyslop.Data.Repositories;
using Honeyslop.Llm.Contracts;
using Honeyslop.Llm.Exceptions;
using Honeyslop.Worker.Honeytokens;
using Honeyslop.Worker.Llm;
using Honeyslop.Worker.Monitoring;
using Honeyslop.Worker.Responses;
using Microsoft.Extensions.Options;

namespace Honeyslop.Worker.Generation;

internal sealed partial class GenerationWorker(
    IGenerationSignal generationSignal,
    ISettingsProvider settingsProvider,
    IServiceScopeFactory serviceScopeFactory,
    ILlmDispatcher llmDispatcher,
    IJsonSerializer<GenerationOutputDto> outputSerializer,
    IPromptBuilder promptBuilder,
    IResponseSanitizer responseSanitizer,
    IOptions<WorkerOptions> options,
    TimeProvider timeProvider,
    ILogger<GenerationWorker> logger
) : BackgroundService
{
    private static readonly TimeSpan IdleInterval = TimeSpan.FromSeconds(2);
    private static readonly TimeSpan OutputInterval = TimeSpan.FromSeconds(1);

    protected override Task ExecuteAsync(CancellationToken stoppingToken)
    {
        return Task.WhenAll(
            Enumerable
                .Range(0, Math.Max(1, options.Value.GenerationWorkers))
                .Select(_ => Task.Run(() => RunAsync(stoppingToken), stoppingToken))
        );
    }

    private async Task RunAsync(CancellationToken stoppingToken)
    {
        while (!stoppingToken.IsCancellationRequested)
            try
            {
                var (entryId, settings) = await ClaimNextAsync(stoppingToken);
                if (entryId is { } id)
                    await GenerateAsync(id, settings, stoppingToken);
                else
                    await generationSignal.WaitAsync(IdleInterval, stoppingToken);
            }
            catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested) { }
            catch (Exception exception)
            {
                LogLoopFailed(logger, exception);
                await generationSignal.WaitAsync(IdleInterval, stoppingToken);
            }
    }

    private async Task<(long? EntryId, HoneyslopSettings Settings)> ClaimNextAsync(CancellationToken cancellationToken)
    {
        var settings = await settingsProvider.GetAsync(cancellationToken);
        if (!settings.GenerationEnabled)
            return (null, settings);

        await using var asyncScope = serviceScopeFactory.CreateAsyncScope();
        var now = await asyncScope
            .ServiceProvider.GetRequiredService<IServerTimeRepository>()
            .GetNowAsync(cancellationToken);
        var entryId = await asyncScope
            .ServiceProvider.GetRequiredService<IEntryRepository>()
            .TryClaimNextAsync(
                options.Value.InstanceName,
                now,
                now - settings.GenerationWait,
                now - settings.ClaimTimeout,
                now - settings.RetryFailedAfter,
                cancellationToken
            );
        return (entryId, settings);
    }

    private async Task GenerateAsync(long entryId, HoneyslopSettings settings, CancellationToken cancellationToken)
    {
        await using var asyncScope = serviceScopeFactory.CreateAsyncScope();
        var entryRepository = asyncScope.ServiceProvider.GetRequiredService<IEntryRepository>();
        var honeytokenRepository = asyncScope.ServiceProvider.GetRequiredService<IHoneytokenRepository>();
        var serverTime = asyncScope.ServiceProvider.GetRequiredService<IServerTimeRepository>();

        var entry = await entryRepository.GetByIdOrDefaultAsync(entryId, cancellationToken);
        if (entry is not { Status: EntryStatus.Pending })
            return;

        var instance = options.Value.InstanceName;
        var startedAt = timeProvider.GetTimestamp();
        var progress = new LatestProgress();
        await using var background = BackgroundWork.Start(
            cancellationToken,
            token => BeatAsync(entryId, settings.HeartbeatInterval, token),
            token => StreamOutputAsync(entryId, progress, token)
        );
        try
        {
            var (generated, completion) = await RespondAsync(
                entry,
                settings,
                honeytokenRepository,
                progress,
                (generator, token) => entryRepository.MarkDispatchedAsync(entryId, instance, generator, token),
                cancellationToken
            );
            var elapsed = timeProvider.GetElapsedTime(startedAt);
            var completed = new Entry
            {
                Id = entryId,
                ResponseStatus = generated.Status,
                ResponseHeaders = [.. generated.Headers],
                ResponseBody = generated.Body,
                Origin = Origin(entry, completion),
                Model = completion?.Model,
                Generator = completion?.Endpoint,
                PromptTokens = completion?.PromptTokens,
                CompletionTokens = completion?.CompletionTokens,
                GenerationMs = (int)elapsed.TotalMilliseconds,
            };
            var now = await serverTime.GetNowAsync(cancellationToken);
            // Before the response, which a client may bring back at once. Storing the response links the two.
            var honeytoken = generated.Honeytoken is { } value
                ? await AddHoneytokenAsync(honeytokenRepository, value, now, cancellationToken)
                : null;
            var stored = false;
            try
            {
                stored = await entryRepository.CompleteAsync(completed, instance, now, cancellationToken);
            }
            finally
            {
                if (!stored && honeytoken is not null)
                    await DeleteHoneytokenAsync(honeytokenRepository, honeytoken);
            }

            if (!stored)
                LogLostOwnership(logger, entryId);

            WorkerMetrics.Generations.WithLabels("ready").Inc();
            WorkerMetrics.GenerationDuration.Observe(elapsed.TotalSeconds);
            WorkerMetrics.CompletionTokens.Inc(completion?.CompletionTokens ?? 0);
            LogGenerated(
                logger,
                entryId,
                entry.Method,
                entry.Host,
                entry.Target,
                generated.Status,
                (int)elapsed.TotalMilliseconds,
                completion?.CompletionTokens
            );
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
            using var shutdown = new CancellationTokenSource(TimeSpan.FromSeconds(5));
            await entryRepository.RequeueAsync(
                entryId,
                instance,
                "Worker stopped during the generation.",
                await serverTime.GetNowAsync(shutdown.Token),
                shutdown.Token
            );
            throw;
        }
        catch (LlmUnavailableException exception)
        {
            await entryRepository.RequeueAsync(
                entryId,
                instance,
                exception.Message,
                await serverTime.GetNowAsync(cancellationToken),
                cancellationToken
            );
            generationSignal.Notify();
            WorkerMetrics.Generations.WithLabels("requeued").Inc();
            LogRequeued(logger, entryId, entry.Method, entry.Host, entry.Target, exception.Message);
        }
        catch (Exception exception) when (!cancellationToken.IsCancellationRequested)
        {
            await entryRepository.FailAsync(
                entryId,
                instance,
                exception.Message,
                options.Value.MaxAttempts,
                await serverTime.GetNowAsync(cancellationToken),
                cancellationToken
            );

            WorkerMetrics.Generations.WithLabels("failed").Inc();
            LogFailed(
                logger,
                entryId,
                entry.Method,
                entry.Host,
                entry.Target,
                entry.Attempts + 1,
                (int)timeProvider.GetElapsedTime(startedAt).TotalMilliseconds,
                exception.Message
            );
        }
    }

    private static EntryOrigin Origin(Entry entry, LlmCompletion? completion)
    {
        if (completion is null)
            return EntryOrigin.Fixed;
        return entry.Guidance is null ? EntryOrigin.Generated : EntryOrigin.Guided;
    }

    private async Task<(GeneratedResponse Response, LlmCompletion? Completion)> RespondAsync(
        Entry entry,
        HoneyslopSettings settings,
        IHoneytokenRepository honeytokenRepository,
        IProgress<LlmProgress> progress,
        Func<string, CancellationToken, Task> dispatched,
        CancellationToken cancellationToken
    )
    {
        var policy = AnswerPolicy.For(entry, settings.AllowRefusals);
        if (FixedResponses.Respond(entry.Host!, entry.Target!, policy) is { } fixedResponse)
            return (fixedResponse, null);

        var bait = settings.AutoHoneytokensEnabled
            ? await CreateBaitAsync(entry, settings, honeytokenRepository, cancellationToken)
            : null;
        var completion = await llmDispatcher.CompleteAsync(
            promptBuilder.Build(entry, policy, bait?.Value),
            settings.GenerationTimeLimit,
            progress,
            dispatched,
            cancellationToken
        );
        if (completion.FinishReason == "length")
            throw new LlmException(Rejections.CutOff);

        var parsed = LlmResponseParser.Parse(completion.Content);
        if (
            policy is { ByOwner: false, MayRefuse: true }
            && parsed.Status == StatusCodes.Status404NotFound
            && FixedResponses.NotFound(policy.Profile.Server, entry.Host!, entry.Target!) is { } notFound
        )
            return (notFound, completion);

        var sanitized = responseSanitizer.Sanitize(parsed, entry, policy, bait);
        if (bait is not null && sanitized.Honeytoken is null)
            LogNoHoneytoken(logger, entry.Id, entry.Method, entry.Host, entry.Target);
        return (sanitized, completion);
    }

    private async Task<Bait> CreateBaitAsync(
        Entry entry,
        HoneyslopSettings settings,
        IHoneytokenRepository honeytokenRepository,
        CancellationToken cancellationToken
    )
    {
        string value;
        do value = HoneytokenValue.Create(settings.AutoHoneytokenMinLength, settings.AutoHoneytokenMaxLength);
        while (await honeytokenRepository.GetByValueOrDefaultAsync(value, cancellationToken) is not null);
        // A response without a honeytoken is better than the 404 after the last attempt.
        return new Bait(value, entry.Attempts + 1 < options.Value.MaxAttempts);
    }

    private static async Task<Honeytoken?> AddHoneytokenAsync(
        IHoneytokenRepository honeytokenRepository,
        string value,
        DateTimeOffset now,
        CancellationToken cancellationToken
    )
    {
        // Nobody has seen it yet, so there is no past to search.
        var honeytoken = new Honeytoken
        {
            Value = value,
            Fields = HoneytokenFields.All,
            CreatedBy = Honeytoken.CreatedAutomatically,
            CreatedAt = now,
        };
        return await honeytokenRepository.TryAddAsync(honeytoken, cancellationToken) ? honeytoken : null;
    }

    // Even when the worker is stopping.
    private async Task DeleteHoneytokenAsync(IHoneytokenRepository honeytokenRepository, Honeytoken honeytoken)
    {
        try
        {
            using var timeout = new CancellationTokenSource(TimeSpan.FromSeconds(5));
            await honeytokenRepository.DeleteAsync([honeytoken.Id], timeout.Token);
        }
        catch (Exception exception)
        {
            LogDeleteFailed(logger, exception, honeytoken.Id);
        }
    }

    private async Task StreamOutputAsync(long entryId, LatestProgress progress, CancellationToken cancellationToken)
    {
        try
        {
            LlmProgress? published = null;
            using var timer = new PeriodicTimer(OutputInterval, timeProvider);
            while (await timer.WaitForNextTickAsync(cancellationToken))
            {
                if (progress.Value is not { } current || ReferenceEquals(current, published))
                    continue;

                await using var asyncScope = serviceScopeFactory.CreateAsyncScope();
                await asyncScope
                    .ServiceProvider.GetRequiredService<IEntryRepository>()
                    .NotifyOutputAsync(
                        outputSerializer.Serialize(new GenerationOutputDto(entryId, current.Tokens, current.Content)),
                        cancellationToken
                    );
                published = current;
            }
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested) { }
        catch (Exception exception)
        {
            LogOutputFailed(logger, exception, entryId);
        }
    }

    private async Task BeatAsync(long entryId, TimeSpan interval, CancellationToken cancellationToken)
    {
        try
        {
            using var timer = new PeriodicTimer(interval, timeProvider);
            while (await timer.WaitForNextTickAsync(cancellationToken))
            {
                await using var asyncScope = serviceScopeFactory.CreateAsyncScope();
                var now = await asyncScope
                    .ServiceProvider.GetRequiredService<IServerTimeRepository>()
                    .GetNowAsync(cancellationToken);
                if (
                    !await asyncScope
                        .ServiceProvider.GetRequiredService<IEntryRepository>()
                        .HeartbeatAsync(entryId, options.Value.InstanceName, now, cancellationToken)
                )
                    return;
            }
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested) { }
        catch (Exception exception)
        {
            LogHeartbeatFailed(logger, exception, entryId);
        }
    }

    [LoggerMessage(LogLevel.Warning, "Entry {entryId} was taken over by another worker; its result is not stored")]
    static partial void LogLostOwnership(ILogger<GenerationWorker> logger, long entryId);

    [LoggerMessage(
        LogLevel.Warning,
        "Entry {entryId} {method} {host}{target} is served without a honeytoken: the model left it out"
    )]
    static partial void LogNoHoneytoken(
        ILogger<GenerationWorker> logger,
        long entryId,
        string? method,
        string? host,
        string? target
    );

    [LoggerMessage(LogLevel.Warning, "Deleting honeytoken {honeytokenId}, which no response has, failed")]
    static partial void LogDeleteFailed(ILogger<GenerationWorker> logger, Exception exception, long honeytokenId);

    [LoggerMessage(LogLevel.Warning, "Heartbeat of entry {entryId} failed")]
    static partial void LogHeartbeatFailed(ILogger<GenerationWorker> logger, Exception exception, long entryId);

    [LoggerMessage(LogLevel.Warning, "Streaming the output of entry {entryId} failed")]
    static partial void LogOutputFailed(ILogger<GenerationWorker> logger, Exception exception, long entryId);

    [LoggerMessage(LogLevel.Error, "Generation loop failed")]
    static partial void LogLoopFailed(ILogger<GenerationWorker> logger, Exception exception);

    [LoggerMessage(
        LogLevel.Information,
        "Generated entry {entryId} {method} {host}{target} -> {status} in {elapsedMs}ms, {completionTokens} tokens"
    )]
    static partial void LogGenerated(
        ILogger<GenerationWorker> logger,
        long entryId,
        string? method,
        string? host,
        string? target,
        int status,
        int elapsedMs,
        int? completionTokens
    );

    [LoggerMessage(
        LogLevel.Warning,
        "Generation of entry {entryId} {method} {host}{target} went back to the queue: {reason}"
    )]
    static partial void LogRequeued(
        ILogger<GenerationWorker> logger,
        long entryId,
        string? method,
        string? host,
        string? target,
        string reason
    );

    [LoggerMessage(
        LogLevel.Warning,
        "Generation of entry {entryId} {method} {host}{target} failed on attempt {attempt} after {elapsedMs}ms: {error}"
    )]
    static partial void LogFailed(
        ILogger<GenerationWorker> logger,
        long entryId,
        string? method,
        string? host,
        string? target,
        int attempt,
        int elapsedMs,
        string error
    );
}
