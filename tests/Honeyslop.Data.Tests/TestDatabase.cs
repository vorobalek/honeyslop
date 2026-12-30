using Microsoft.AspNetCore.Hosting;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Npgsql;

namespace Honeyslop.Data.Tests;

public sealed class TestDatabase(string connectionString) : IAsyncDisposable
{
    private readonly IHost _host = new HostBuilder()
        .ConfigureWebHost(builder => builder
            .AddDatabase(connectionString)
            .Configure(_ => { }))
        .Build();

    public string ConnectionString => connectionString;

    public ValueTask DisposeAsync()
    {
        _host.Dispose();
        using var connection = new NpgsqlConnection(connectionString);
        NpgsqlConnection.ClearPool(connection);
        return ValueTask.CompletedTask;
    }

    public AsyncServiceScope CreateScope()
    {
        return _host.Services.CreateAsyncScope();
    }
}
