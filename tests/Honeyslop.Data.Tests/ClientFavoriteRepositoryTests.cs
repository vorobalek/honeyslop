using Honeyslop.Data.Entities;
using Honeyslop.Data.Enums;
using Honeyslop.Data.Repositories;
using Honeyslop.Tests;
using Microsoft.Extensions.DependencyInjection;

namespace Honeyslop.Data.Tests;

[TestClass]
[TestCategory("Integration")]
public sealed class ClientFavoriteRepositoryTests : DatabaseTests
{
    [TestMethod]
    public async Task AddAsync_MarksOnceAndRemoveAsyncTakesTheMarkOff()
    {
        var ip = $"198.51.100.{Random.Shared.Next(1, 254)}-{Unique.String(6)}";
        var other = ip + "0";
        await using var scope = Database.CreateScope();
        var repository = scope.ServiceProvider.GetRequiredService<IClientFavoriteRepository>();

        await repository.AddAsync(ip, "operator", DateTimeOffset.UtcNow, CancellationToken.None);
        await repository.AddAsync(ip, null, DateTimeOffset.UtcNow, CancellationToken.None);
        var all = await repository.GetAllAsync(CancellationToken.None);
        var found = await repository.GetAnyOfAsync([ip, other], CancellationToken.None);
        await repository.RemoveAsync(ip, CancellationToken.None);
        await repository.RemoveAsync(ip, CancellationToken.None);

        Assert.AreEqual(1, all.Count(x => x == ip));
        CollectionAssert.AreEqual(new[] { ip }, found);
        Assert.IsEmpty(await repository.GetAnyOfAsync([ip], CancellationToken.None));
    }

    [TestMethod]
    public async Task GetClientsAsync_GivenAddresses_ListsAndCountsOnlyThem()
    {
        var ip = $"203.0.113.{Random.Shared.Next(1, 254)}-{Unique.String(6)}";
        var now = DateTimeOffset.UtcNow;
        await using var scope = Database.CreateScope();
        var repository = scope.ServiceProvider.GetRequiredService<IRequestRepository>();
        await repository.AddRangeAsync(
            [Record(ip, now), Record(ip, now), Record(ip + "0", now)],
            CancellationToken.None
        );

        var clients = await repository.GetClientsAsync(
            now.AddHours(-1),
            [ip],
            ClientOrder.LastSeenAt,
            SortDirection.Desc,
            0,
            10,
            CancellationToken.None
        );

        Assert.AreEqual((ip, 2), (clients.Single().ClientIp, clients.Single().Requests));
        Assert.AreEqual(1, await repository.CountClientsAsync(now.AddHours(-1), [ip], CancellationToken.None));
        Assert.AreEqual(0, await repository.CountClientsAsync(now.AddHours(1), [ip], CancellationToken.None));
        Assert.AreEqual(0, await repository.CountClientsAsync(now.AddHours(-1), [], CancellationToken.None));
    }

    private static RequestRecord Record(string clientIp, DateTimeOffset receivedAt)
    {
        return new RequestRecord
        {
            ReceivedAt = receivedAt,
            ClientIp = clientIp,
            Method = "GET",
            Host = "example.test",
            Target = "/",
            Outcome = RequestOutcome.Hit,
        };
    }
}
