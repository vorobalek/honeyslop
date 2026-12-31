using Honeyslop.Data.Repositories;
using Honeyslop.Trap.Hits;
using Honeyslop.Trap.Hits.Internals;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging.Abstractions;
using Moq;

namespace Honeyslop.Trap.Tests.Hits;

[TestClass]
public sealed class HitFlushServiceTests
{
    [TestMethod]
    public async Task FlushAsync_DatabaseFails_KeepsWhatWasNotStored()
    {
        var now = DateTimeOffset.UtcNow;
        var stored = new List<HitBatch>();
        var failing = true;
        var repository = new Mock<IEntryRepository>();
        repository
            .Setup(x =>
                x.AddHitsAsync(
                    It.IsAny<long>(),
                    It.IsAny<long>(),
                    It.IsAny<DateTimeOffset>(),
                    It.IsAny<CancellationToken>()
                )
            )
            .Returns(
                (long id, long hits, DateTimeOffset at, CancellationToken _) =>
                {
                    if (failing && stored.Count == 1)
                        throw new InvalidOperationException("The database is away.");
                    stored.Add(new HitBatch(id, hits, at));
                    return Task.CompletedTask;
                }
            );
        var counter = new HitCounter();
        for (var id = 1; id <= 3; id++)
            counter.Add(id, now);
        using var service = new HitFlushService(
            counter,
            new ServiceCollection()
                .AddSingleton(repository.Object)
                .BuildServiceProvider()
                .GetRequiredService<IServiceScopeFactory>(),
            TestOptions.Trap(),
            NullLogger<HitFlushService>.Instance
        );

        await service.FlushAsync(CancellationToken.None);
        Assert.HasCount(1, stored);
        failing = false;
        await service.FlushAsync(CancellationToken.None);

        CollectionAssert.AreEquivalent(
            new[] { new HitBatch(1, 1, now), new HitBatch(2, 1, now), new HitBatch(3, 1, now) },
            stored
        );
        Assert.HasCount(0, counter.Drain());
    }
}
