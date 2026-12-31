using Honeyslop.Data.Entities;
using Honeyslop.Data.Enums;
using Honeyslop.Data.Repositories;
using Honeyslop.Tests;
using Microsoft.Extensions.DependencyInjection;

namespace Honeyslop.Data.Tests;

[TestClass]
[TestCategory("Integration")]
public sealed class ComponentInstanceRepositoryTests : DatabaseTests
{
    [TestMethod]
    public async Task ReportAsync_Again_ReplacesTheVersionOfTheReplica()
    {
        var name = Unique.String(8);
        var startedAt = new DateTimeOffset(2026, 12, 1, 0, 0, 0, TimeSpan.Zero);

        await RunAsync(x => x.ReportAsync(ComponentKind.Trap, name, null, startedAt, CancellationToken.None));
        await RunAsync(x =>
            x.ReportAsync(ComponentKind.Trap, name, "51faebb", startedAt.AddDays(1), CancellationToken.None)
        );
        await RunAsync(x => x.ReportAsync(ComponentKind.Worker, name, "abcdef0", startedAt, CancellationToken.None));

        var instances = await GetAsync(name);
        Assert.AreEqual(2, instances.Length);
        var trap = instances.Single(x => x.Component == ComponentKind.Trap);
        Assert.AreEqual(("51faebb", startedAt.AddDays(1)), (trap.Commit, trap.StartedAt));
    }

    [TestMethod]
    public async Task DeleteUnseenSinceAsync_KeepsTheMigrator()
    {
        var name = Unique.String(8);
        await RunAsync(x =>
            x.ReportAsync(ComponentKind.Worker, name, null, DateTimeOffset.UtcNow, CancellationToken.None)
        );
        await RunAsync(x =>
            x.ReportAsync(ComponentKind.Migrator, name, null, DateTimeOffset.UtcNow, CancellationToken.None)
        );

        await RunAsync(x => x.DeleteUnseenSinceAsync(DateTimeOffset.UtcNow.AddHours(1), CancellationToken.None));

        Assert.AreEqual(ComponentKind.Migrator, (await GetAsync(name)).Single().Component);
    }

    private async Task<ComponentInstance[]> GetAsync(string name)
    {
        await using var scope = Database.CreateScope();
        var instances = await scope
            .ServiceProvider.GetRequiredService<IComponentInstanceRepository>()
            .GetAllAsync(CancellationToken.None);
        return [.. instances.Where(x => x.Name == name)];
    }

    private async Task RunAsync(Func<IComponentInstanceRepository, Task> action)
    {
        await using var scope = Database.CreateScope();
        await action(scope.ServiceProvider.GetRequiredService<IComponentInstanceRepository>());
    }
}
