using System.Threading.Channels;
using Honeyslop.Data.Notifications;
using Honeyslop.Tests;
using Npgsql;

namespace Honeyslop.Data.Tests;

[TestClass]
[TestCategory("Integration")]
public sealed class ChangeFeedTests : DatabaseTests
{
    [TestMethod]
    public async Task ListenAsync_BrokenConnection_IsReportedAndBroughtBackUntilStopped()
    {
        var name = $"feed_{Unique.String(8).ToLowerInvariant()}";
        var feed = new ChangeFeed(
            new NpgsqlConnectionStringBuilder(Database.ConnectionString) { ApplicationName = name }.ConnectionString,
            new ImmediateTime()
        );
        var events = Channel.CreateUnbounded<string>();
        using var stop = new CancellationTokenSource();
        var listening = feed.ListenAsync(
            [name],
            () => events.Writer.TryWrite("connected"),
            (channel, payload) => events.Writer.TryWrite($"{channel} {payload}"),
            _ => events.Writer.TryWrite("disconnected"),
            stop.Token
        );

        Assert.AreEqual("connected", await NextAsync());
        await ExecuteAsync(Database.ConnectionString, $"notify {name}, '1'");
        Assert.AreEqual($"{name} 1", await NextAsync());
        await ExecuteAsync(
            PostgresDatabase.SuperuserConnectionString,
            $"select pg_terminate_backend(pid) from pg_stat_activity where application_name = '{name}'"
        );
        Assert.AreEqual("disconnected", await NextAsync());
        Assert.AreEqual("connected", await NextAsync());
        await ExecuteAsync(Database.ConnectionString, $"notify {name}, '2'");
        Assert.AreEqual($"{name} 2", await NextAsync());

        await stop.CancelAsync();
        await listening;

        async Task<string> NextAsync()
        {
            return await events.Reader.ReadAsync().AsTask().WaitAsync(TimeSpan.FromSeconds(30));
        }
    }

    private static async Task ExecuteAsync(string connectionString, string sql)
    {
        await using var connection = new NpgsqlConnection(connectionString);
        await connection.OpenAsync();
        await using var command = new NpgsqlCommand(sql, connection);
        await command.ExecuteNonQueryAsync();
    }

    // Reconnects without the pause.
    private sealed class ImmediateTime : TimeProvider
    {
        public override ITimer CreateTimer(TimerCallback callback, object? state, TimeSpan dueTime, TimeSpan period)
        {
            return base.CreateTimer(callback, state, TimeSpan.Zero, period);
        }
    }
}
