using Honeyslop.Data.Notifications;
using Honeyslop.Data.Providers;

namespace Honeyslop.Worker.Generation;

internal sealed partial class ChangeListener(
    ChangeFeed feed,
    IGenerationSignal generationSignal,
    ISettingsProvider settingsProvider,
    ILogger<ChangeListener> logger
) : BackgroundService
{
    protected override Task ExecuteAsync(CancellationToken stoppingToken)
    {
        return feed.ListenAsync(
            [Channels.Entries, Channels.Settings],
            OnConnected,
            Dispatch,
            exception => LogDisconnected(logger, exception),
            stoppingToken
        );
    }

    private void OnConnected()
    {
        settingsProvider.Reset();
        generationSignal.Notify();
        LogListening(logger);
    }

    internal void Dispatch(string channel, string payload)
    {
        if (channel == Channels.Settings)
            settingsProvider.Reset();
        else
            generationSignal.Notify();
    }

    [LoggerMessage(LogLevel.Information, "Listening for entry and settings changes")]
    static partial void LogListening(ILogger<ChangeListener> logger);

    [LoggerMessage(LogLevel.Warning, "Lost the database notifications, reconnecting")]
    static partial void LogDisconnected(ILogger<ChangeListener> logger, Exception exception);
}
