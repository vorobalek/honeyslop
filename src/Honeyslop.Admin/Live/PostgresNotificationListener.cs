using System.Globalization;
using Honeyslop.Admin.Core.Access;
using Honeyslop.Admin.Core.Services;
using Honeyslop.Admin.Live.Contracts;
using Honeyslop.Admin.Live.Enums;
using Honeyslop.Common.Serializers;
using Honeyslop.Data.Notifications;
using Honeyslop.Llm.Contracts;

namespace Honeyslop.Admin.Live;

internal sealed partial class PostgresNotificationListener(
    ChangeFeed feed,
    ILiveSubscriptions subscriptions,
    IJsonSerializer<GenerationOutputDto> outputSerializer,
    IGenerationOutputStore outputStore,
    IPublicView publicView,
    ILogger<PostgresNotificationListener> logger
) : BackgroundService
{
    protected override Task ExecuteAsync(CancellationToken stoppingToken)
    {
        return feed.ListenAsync(
            [
                Channels.Entries,
                Channels.Requests,
                Channels.Outputs,
                Channels.Reports,
                Channels.Settings,
                Channels.Clients,
                Channels.Favorites,
                Channels.Honeytokens,
            ],
            OnConnected,
            Dispatch,
            exception => LogDisconnected(logger, exception),
            stoppingToken
        );
    }

    private void OnConnected()
    {
        LogListening(logger);
        subscriptions.PublishEverything();
    }

    private void Dispatch(string channel, string payload)
    {
        if (channel == Channels.Settings)
        {
            publicView.Reset();
        }
        else if (channel == Channels.Requests)
        {
            subscriptions.Publish(new LiveChange(LiveTopic.Requests));
        }
        else if (channel == Channels.Reports)
        {
            subscriptions.Publish(new LiveChange(LiveTopic.Reports));
        }
        else if (channel == Channels.Clients)
        {
            subscriptions.Publish(new LiveChange(LiveTopic.Clients));
        }
        else if (channel == Channels.Favorites)
        {
            subscriptions.Publish(new LiveChange(LiveTopic.Favorites));
        }
        else if (channel == Channels.Honeytokens)
        {
            subscriptions.Publish(new LiveChange(LiveTopic.Honeytokens));
        }
        else if (channel == Channels.Outputs)
        {
            if (outputSerializer.Deserialize(payload) is not { } output)
                return;
            outputStore.Set(output);
            subscriptions.Publish(new LiveChange(LiveTopic.Outputs, output.EntryId));
        }
        else if (long.TryParse(payload, NumberStyles.Integer, CultureInfo.InvariantCulture, out var entryId))
        {
            subscriptions.Publish(new LiveChange(LiveTopic.Entries, entryId));
        }
        else
        {
            subscriptions.Publish(new LiveChange(LiveTopic.Entries));
        }
    }

    [LoggerMessage(LogLevel.Information, "Listening for database changes")]
    static partial void LogListening(ILogger<PostgresNotificationListener> logger);

    [LoggerMessage(LogLevel.Warning, "Lost the database change feed, reconnecting")]
    static partial void LogDisconnected(ILogger<PostgresNotificationListener> logger, Exception exception);
}
