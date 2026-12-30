namespace Honeyslop.Data.Tests;

public abstract class DatabaseTests
{
    protected TestDatabase Database { get; private set; } = null!;

    [TestInitialize]
    public async Task CopyDatabaseAsync()
    {
        Database = await PostgresDatabase.CopyAsync();
    }

    [TestCleanup]
    public async Task DisposeDatabaseAsync()
    {
        await Database.DisposeAsync();
    }
}
