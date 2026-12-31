using Npgsql;

namespace Honeyslop.Data.Notifications;

// Keeps one connection listening and brings it back when it breaks. What changes in between is lost, so onConnected has to reload it.
public sealed class ChangeFeed(string connectionString, TimeProvider timeProvider)
{
    private static readonly TimeSpan ReconnectDelay = TimeSpan.FromSeconds(5);

    private readonly string _connectionString = new NpgsqlConnectionStringBuilder(connectionString)
    {
        KeepAlive = 30,
        Pooling = false,
    }.ConnectionString;

    public async Task ListenAsync(
        IReadOnlyCollection<string> channels,
        Action onConnected,
        Action<string, string> onNotification,
        Action<Exception> onDisconnected,
        CancellationToken cancellationToken
    )
    {
        while (!cancellationToken.IsCancellationRequested)
            try
            {
                await using var connection = new NpgsqlConnection(_connectionString);
                connection.Notification += (_, notification) =>
                    onNotification(notification.Channel, notification.Payload);
                await connection.OpenAsync(cancellationToken);
                await using (
                    var command = new NpgsqlCommand(string.Concat(channels.Select(x => $"listen {x};")), connection)
                )
                {
                    await command.ExecuteNonQueryAsync(cancellationToken);
                }

                onConnected();
                while (!cancellationToken.IsCancellationRequested)
                    await connection.WaitAsync(cancellationToken);
            }
            catch (Exception) when (cancellationToken.IsCancellationRequested)
            {
                return;
            }
            catch (Exception exception)
            {
                onDisconnected(exception);
                await Task.Delay(ReconnectDelay, timeProvider, cancellationToken)
                    .ConfigureAwait(ConfigureAwaitOptions.SuppressThrowing);
            }
    }
}
