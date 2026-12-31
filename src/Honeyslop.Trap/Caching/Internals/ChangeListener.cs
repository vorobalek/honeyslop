using System.Globalization;
using Honeyslop.Data.Notifications;
using Honeyslop.Data.Providers;
using Honeyslop.Trap.Settings;

namespace Honeyslop.Trap.Caching.Internals;

internal sealed partial class ChangeListener(
    ChangeFeed feed,
    IResponseCache responseCache,
    ISettingsProvider settingsProvider,
    IClientSettings clientSettings,
    ILogger<ChangeListener> logger
) : BackgroundService
{
    protected override Task ExecuteAsync(CancellationToken stoppingToken)
    {
        return feed.ListenAsync(
            [Channels.Entries, Channels.Settings, Channels.Clients],
            OnConnected,
            Dispatch,
            OnDisconnected,
            stoppingToken
        );
    }

    private void OnConnected()
    {
        responseCache.Enable();
        settingsProvider.Reset();
        clientSettings.Reset();
        LogListening(logger);
    }

    private void OnDisconnected(Exception exception)
    {
        responseCache.Disable();
        LogDisconnected(logger, exception);
    }

    internal void Dispatch(string channel, string payload)
    {
        if (channel == Channels.Settings)
            settingsProvider.Reset();
        else if (channel == Channels.Clients)
            clientSettings.Reset();
        else if (long.TryParse(payload, NumberStyles.Integer, CultureInfo.InvariantCulture, out var entryId))
            responseCache.Evict(entryId);
        else
            responseCache.Clear();
    }

    [LoggerMessage(LogLevel.Information, "Listening for entry and settings changes")]
    static partial void LogListening(ILogger<ChangeListener> logger);

    [LoggerMessage(LogLevel.Warning, "Lost the change feed, serving without the memory cache until it is back")]
    static partial void LogDisconnected(ILogger<ChangeListener> logger, Exception exception);
}
