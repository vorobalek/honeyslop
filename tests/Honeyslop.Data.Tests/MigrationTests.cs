using System.Security.Cryptography;
using Honeyslop.Tests;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;
using Microsoft.Extensions.DependencyInjection;
using Npgsql;

namespace Honeyslop.Data.Tests;

[TestClass]
[TestCategory("Integration")]
public sealed class MigrationTests : DatabaseTests
{
    [TestMethod]
    public async Task Migrate_CreatesTheDatabaseOwnedByTheServiceRole()
    {
        await using var connection = new NpgsqlConnection(PostgresDatabase.SuperuserConnectionString);
        await connection.OpenAsync();
        await using var command = new NpgsqlCommand(
            "select pg_get_userbyid(datdba) from pg_database where datname = @database",
            connection
        );
        command.Parameters.AddWithValue("database", PostgresDatabase.Database);

        var owner = await command.ExecuteScalarAsync();

        Assert.AreEqual(PostgresDatabase.Role, owner);
    }

    [TestMethod]
    public async Task Migrate_SecondRun_HasNothingToApply()
    {
        await using var scope = Database.CreateScope();
        var database = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>().Database;

        await database.MigrateAsync();

        Assert.AreEqual(0, (await database.GetPendingMigrationsAsync()).Count());
    }

    [TestMethod]
    public async Task Migrate_DelaysInSeconds_BecomeMilliseconds()
    {
        var connectionString = new NpgsqlConnectionStringBuilder(PostgresDatabase.RoleConnectionString)
        {
            Database = $"conversion_{Unique.String(8).ToLowerInvariant()}",
        }.ConnectionString;
        await using var services = new ServiceCollection()
            .AddDbContext<ApplicationDbContext>(x =>
                x.UseNpgsql(connectionString, y => y.MigrationsAssembly("Honeyslop.Migrator"))
            )
            .BuildServiceProvider();
        await using var scope = services.CreateAsyncScope();
        var migrator = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>().GetService<IMigrator>();
        await migrator.MigrateAsync("20261119171021_ef_abuse_report_bounces");

        long entryId;
        await using (var connection = new NpgsqlConnection(connectionString))
        {
            await connection.OpenAsync();
            await using (
                var command = new NpgsqlCommand(
                    "insert into entry (key_hash, method, host, target, status, attempts, hits, created_at, updated_at, response_delay_seconds) "
                        + "values (@key, 'GET', 'a.example', '/', 1, 0, 0, now(), now(), 3) returning id",
                    connection
                )
            )
            {
                command.Parameters.AddWithValue("key", RandomNumberGenerator.GetBytes(32));
                entryId = (long)(await command.ExecuteScalarAsync())!;
            }

            await using (
                var command = new NpgsqlCommand(
                    "insert into setting (key, value, updated_at) values ('response_delay_seconds', '7', now())",
                    connection
                )
            )
            {
                await command.ExecuteNonQueryAsync();
            }
        }

        await migrator.MigrateAsync("20261119180806_ef_millisecond_and_client_delays");

        await using var check = new NpgsqlConnection(connectionString);
        await check.OpenAsync();
        await using var delay = new NpgsqlCommand(
            "select response_delay_milliseconds from entry where id = @id",
            check
        );
        delay.Parameters.AddWithValue("id", entryId);
        await using var setting = new NpgsqlCommand(
            "select value from setting where key = 'response_delay_milliseconds'",
            check
        );
        Assert.AreEqual(3000, await delay.ExecuteScalarAsync());
        Assert.AreEqual("7000", await setting.ExecuteScalarAsync());

        await migrator.MigrateAsync();

        await using var left = new NpgsqlCommand(
            "select (select count(*) from information_schema.columns where table_name = 'entry' and column_name = 'response_delay_seconds') + "
                + "(select count(*) from setting where key = 'response_delay_seconds')",
            check
        );
        Assert.AreEqual(0L, await left.ExecuteScalarAsync());
        Assert.AreEqual(3000, await delay.ExecuteScalarAsync());
    }

    [TestMethod]
    public async Task Migrate_AddressesOfDualStackSockets_BecomeTheOnesOfTheClients()
    {
        var connectionString = new NpgsqlConnectionStringBuilder(PostgresDatabase.RoleConnectionString)
        {
            Database = $"addresses_{Unique.String(8).ToLowerInvariant()}",
        }.ConnectionString;
        await using var services = new ServiceCollection()
            .AddDbContext<ApplicationDbContext>(x =>
                x.UseNpgsql(connectionString, y => y.MigrationsAssembly("Honeyslop.Migrator"))
            )
            .BuildServiceProvider();
        await using var scope = services.CreateAsyncScope();
        var migrator = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>().GetService<IMigrator>();
        await migrator.MigrateAsync("20261230154639_ef_static_entries");
        await using var connection = new NpgsqlConnection(connectionString);
        await connection.OpenAsync();
        await using (
            var command = new NpgsqlCommand(
                """
                insert into request (received_at, client_ip, method, host, target, outcome, response_status, duration_ms, instance)
                values (now(), '::ffff:192.0.2.1', 'GET', 'a', '/', 0, 200, 1, 't'), (now(), '2001:db8::1', 'GET', 'a', '/', 0, 200, 1, 't');
                insert into entry (key_hash, method, host, target, client_ip, status, attempts, hits, for_static, created_at, updated_at)
                values ('a', 'GET', 'a', '/', '::ffff:192.0.2.1', 2, 3, 0, false, now(), now()), ('b', 'GET', 'a', '/b', '192.0.2.1', 2, 1, 0, false, now(), now());
                insert into abuse_report (client_ip, recipients, subject, body, requested_by, status, attempts, claimed_at, created_at, updated_at)
                values ('192.0.2.1', '{}', 's', 'plain', 'x', 0, 0, null, now(), now()), ('::ffff:192.0.2.1', '{}', 's', 'mapped', 'x', 0, 0, null, now(), now()),
                    ('::ffff:192.0.2.2', '{}', 's', 'alone', 'x', 0, 0, null, now(), now()),
                    ('192.0.2.3', '{}', 's', 'waiting', 'x', 0, 0, null, now(), now()), ('::ffff:192.0.2.3', '{}', 's', 'sending', 'x', 0, 0, now(), now(), now());
                """,
                connection
            )
        )
        {
            await command.ExecuteNonQueryAsync();
        }

        await migrator.MigrateAsync();

        await using var requests = new NpgsqlCommand(
            "select string_agg(client_ip, ' ' order by id) from request",
            connection
        );
        await using var reports = new NpgsqlCommand(
            "select string_agg(body || ' ' || client_ip || ' ' || status, ', ' order by id) from abuse_report",
            connection
        );
        await using var entries = new NpgsqlCommand(
            "select string_agg(client_ip || ' ' || exhausted, ', ' order by id) from entry",
            connection
        );
        Assert.AreEqual("192.0.2.1 true, 192.0.2.1 false", await entries.ExecuteScalarAsync());
        Assert.AreEqual("192.0.2.1 2001:db8::1", await requests.ExecuteScalarAsync());
        Assert.AreEqual(
            "plain 192.0.2.1 0, mapped 192.0.2.1 2, alone 192.0.2.2 0, waiting 192.0.2.3 2, sending 192.0.2.3 0",
            await reports.ExecuteScalarAsync()
        );
    }
}
