using Honeyslop.Data.Repositories;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Npgsql;
using Testcontainers.PostgreSql;

namespace Honeyslop.Data.Tests;

[TestClass]
public static class PostgresDatabase
{
    public const string Role = "honeyslop";
    public const string Database = "honeyslop";
    private const string RolePassword = "honeyslop";

    private static PostgreSqlContainer? _container;

    public static string SuperuserConnectionString => _container!.GetConnectionString();

    public static string RoleConnectionString =>
        new NpgsqlConnectionStringBuilder(SuperuserConnectionString)
        {
            Database = Database,
            Username = Role,
            Password = RolePassword,
        }.ConnectionString;

    [AssemblyInitialize]
    public static async Task InitializeAsync(TestContext _)
    {
        _container = new PostgreSqlBuilder("postgres:18").Build();
        await _container.StartAsync();

        await using (var connection = new NpgsqlConnection(SuperuserConnectionString))
        {
            await connection.OpenAsync();
            await using var command = new NpgsqlCommand(
                $"create role {Role} with login createdb password '{RolePassword}'",
                connection
            );
            await command.ExecuteNonQueryAsync();
        }

        await using var template = new TestDatabase(RoleConnectionString);
        await using var scope = template.CreateScope();
        await scope.ServiceProvider.GetRequiredService<ApplicationDbContext>().Database.MigrateAsync();
    }

    [AssemblyCleanup]
    public static async Task CleanupAsync()
    {
        if (_container is not null)
            await _container.DisposeAsync();
    }

    // A copy of the migrated database: what a test does to every record there touches no other test.
    public static async Task<TestDatabase> CopyAsync()
    {
        var name = $"test_{Guid.NewGuid():N}";
        await using var connection = new NpgsqlConnection(SuperuserConnectionString);
        await connection.OpenAsync();
        await using var command = new NpgsqlCommand(
            $"create database {name} with template {Database} owner {Role}",
            connection
        );
        await command.ExecuteNonQueryAsync();
        return new TestDatabase(
            new NpgsqlConnectionStringBuilder(RoleConnectionString) { Database = name }.ConnectionString
        );
    }

    public static IEntryRepository Repository(this AsyncServiceScope scope)
    {
        return scope.ServiceProvider.GetRequiredService<IEntryRepository>();
    }
}
