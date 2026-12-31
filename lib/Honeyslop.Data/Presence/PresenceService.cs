using Honeyslop.Data.Repositories;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace Honeyslop.Data.Presence;

internal sealed partial class PresenceService(
    IServiceScopeFactory serviceScopeFactory,
    IOptions<PresenceOptions> options,
    TimeProvider timeProvider,
    ILogger<PresenceService> logger
) : BackgroundService
{
    private readonly DateTimeOffset _startedAt = timeProvider.GetUtcNow();

    public override async Task StopAsync(CancellationToken cancellationToken)
    {
        await base.StopAsync(cancellationToken);
        await TryAsync(
            async (repository, token) =>
            {
                foreach (var component in options.Value.Commits.Keys)
                    await repository.DeleteAsync(component, options.Value.InstanceName, token);
            },
            cancellationToken
        );
    }

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        using var timer = new PeriodicTimer(PresenceOptions.ReportInterval, timeProvider);
        try
        {
            do
            {
                await TryAsync(
                    async (repository, token) =>
                    {
                        foreach (var (component, commit) in options.Value.Commits)
                            await repository.ReportAsync(
                                component,
                                options.Value.InstanceName,
                                commit,
                                _startedAt,
                                token
                            );
                    },
                    stoppingToken
                );
            } while (await timer.WaitForNextTickAsync(stoppingToken));
        }
        catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested) { }
    }

    private async Task TryAsync(
        Func<IComponentInstanceRepository, CancellationToken, Task> action,
        CancellationToken cancellationToken
    )
    {
        try
        {
            await using var asyncScope = serviceScopeFactory.CreateAsyncScope();
            await action(
                asyncScope.ServiceProvider.GetRequiredService<IComponentInstanceRepository>(),
                cancellationToken
            );
        }
        catch (Exception exception) when (!cancellationToken.IsCancellationRequested)
        {
            LogFailed(logger, exception);
        }
        catch (OperationCanceledException) { }
    }

    [LoggerMessage(LogLevel.Warning, "Failed to report the running version")]
    static partial void LogFailed(ILogger<PresenceService> logger, Exception exception);
}
