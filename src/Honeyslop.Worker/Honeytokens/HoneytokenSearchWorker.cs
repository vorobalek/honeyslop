using Honeyslop.Data.Repositories;

namespace Honeyslop.Worker.Honeytokens;

// Finds new honeytokens in the entries and the requests stored before them. Those after are searched as they are stored.
internal sealed partial class HoneytokenSearchWorker(
    IServiceScopeFactory scopeFactory,
    TimeProvider timeProvider,
    ILogger<HoneytokenSearchWorker> logger
) : BackgroundService
{
    private const int Page = 1000;
    private static readonly TimeSpan Idle = TimeSpan.FromSeconds(5);

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        while (!stoppingToken.IsCancellationRequested)
        {
            var worked = false;
            try
            {
                await using var scope = scopeFactory.CreateAsyncScope();
                worked = await scope
                    .ServiceProvider.GetRequiredService<IHoneytokenRepository>()
                    .SearchPastAsync(Page, stoppingToken);
            }
            catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested)
            {
                return;
            }
            catch (Exception exception)
            {
                LogFailed(logger, exception);
            }

            if (!worked)
                await Task.Delay(Idle, timeProvider, stoppingToken)
                    .ConfigureAwait(ConfigureAwaitOptions.SuppressThrowing);
        }
    }

    [LoggerMessage(LogLevel.Warning, "Searching the past for honeytokens failed, retrying")]
    static partial void LogFailed(ILogger<HoneytokenSearchWorker> logger, Exception exception);
}
