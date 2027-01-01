using Honeyslop.Data.Contracts;
using Honeyslop.Data.Entities;
using Honeyslop.Data.Enums;
using Honeyslop.Data.Repositories;
using Honeyslop.Tests;
using Microsoft.Extensions.DependencyInjection;

namespace Honeyslop.Data.Tests;

[TestClass]
[TestCategory("Integration")]
public sealed class RequestRepositoryTests : DatabaseTests
{
    [TestMethod]
    public async Task AddRangeAsync_StoresTheBatchAndSummarizesTheClient()
    {
        var clientIp = $"198.51.100.{Random.Shared.Next(1, 254)}-{Unique.String(6)}";
        var now = DateTimeOffset.UtcNow;
        await using (var scope = Database.CreateScope())
        {
            await scope
                .ServiceProvider.GetRequiredService<IRequestRepository>()
                .AddRangeAsync(
                    [
                        Record(clientIp, "a.example.test", "/.env", now.AddMinutes(-3), RequestOutcome.Generated),
                        Record(clientIp, "a.example.test", "/.git/config", now.AddMinutes(-2), RequestOutcome.Hit),
                        Record(
                            clientIp,
                            "b.example.test",
                            "/.env",
                            now.AddMinutes(-1),
                            RequestOutcome.Static,
                            "curl/8.4"
                        ),
                    ],
                    CancellationToken.None
                );
        }

        await using var readScope = Database.CreateScope();
        var repository = readScope.ServiceProvider.GetRequiredService<IRequestRepository>();
        var page = await repository.GetPageAsync(
            clientIp,
            null,
            null,
            null,
            null,
            null,
            null,
            null,
            null,
            null,
            RequestOrder.ReceivedAt,
            SortDirection.Desc,
            0,
            10,
            CancellationToken.None
        );
        var hits = await repository.CountAsync(
            clientIp,
            null,
            null,
            [RequestOutcome.Hit],
            null,
            null,
            null,
            null,
            null,
            null,
            null,
            CancellationToken.None
        );
        var afterFirst = await repository.CountAsync(
            clientIp,
            null,
            null,
            null,
            null,
            null,
            null,
            null,
            null,
            null,
            page[^1].Id,
            CancellationToken.None
        );
        var client = (
            await repository.GetClientsAsync(
                now.AddHours(-1),
                null,
                ClientOrder.LastSeenAt,
                SortDirection.Desc,
                0,
                1000,
                CancellationToken.None
            )
        ).Single(x => x.ClientIp == clientIp);

        CollectionAssert.AreEqual(new[] { "/.env", "/.git/config", "/.env" }, page.Select(x => x.Target).ToArray());
        var byPath = await repository.GetPageAsync(
            clientIp,
            null,
            null,
            null,
            null,
            null,
            null,
            null,
            null,
            null,
            RequestOrder.Target,
            SortDirection.Asc,
            0,
            10,
            CancellationToken.None
        );
        var byRequests = await repository.GetClientsAsync(
            now.AddHours(-1),
            null,
            ClientOrder.Requests,
            SortDirection.Desc,
            0,
            1000,
            CancellationToken.None
        );
        Assert.AreEqual(1, hits);
        CollectionAssert.AreEqual(new[] { "/.env", "/.env", "/.git/config" }, byPath.Select(x => x.Target).ToArray());
        Assert.IsTrue(byRequests.Zip(byRequests.Skip(1)).All(x => x.First.Requests >= x.Second.Requests));
        Assert.AreEqual(2, afterFirst);
        Assert.AreEqual(3, client.Requests);
        Assert.AreEqual(2, client.Hosts);
        Assert.AreEqual(2, client.Targets);
        Assert.AreEqual("curl/8.4", client.LastUserAgent);
    }

    [TestMethod]
    public async Task GetPageAsync_ByTime_FollowsTheTimesRatherThanTheOrderOfLogging()
    {
        var clientIp = $"203.0.113.{Random.Shared.Next(1, 254)}-{Unique.String(6)}";
        var now = DateTimeOffset.UtcNow;
        await using var scope = Database.CreateScope();
        var repository = scope.ServiceProvider.GetRequiredService<IRequestRepository>();
        var quick = Record(clientIp, "a.example.test", "/quick", now, RequestOutcome.Hit);
        quick.UserAgent = "quick";
        await repository.AddRangeAsync([quick], CancellationToken.None);
        await repository.AddRangeAsync(
            [Record(clientIp, "a.example.test", "/held", now.AddMinutes(-4), RequestOutcome.Generated)],
            CancellationToken.None
        );

        var newest = await repository.GetPageAsync(
            clientIp,
            null,
            null,
            null,
            null,
            null,
            null,
            null,
            null,
            null,
            RequestOrder.ReceivedAt,
            SortDirection.Desc,
            0,
            10,
            CancellationToken.None
        );
        var oldest = await repository.GetPageAsync(
            clientIp,
            null,
            null,
            null,
            null,
            null,
            null,
            null,
            null,
            null,
            RequestOrder.ReceivedAt,
            SortDirection.Asc,
            0,
            10,
            CancellationToken.None
        );

        var held = await repository.GetClientOrDefaultAsync(clientIp, CancellationToken.None);

        Assert.AreEqual("quick", held!.LastUserAgent);
        Assert.AreEqual("/quick /held", string.Join(' ', newest.Select(x => x.Target)));
        Assert.AreEqual("/held /quick", string.Join(' ', oldest.Select(x => x.Target)));
    }

    [TestMethod]
    public async Task GetTimingsAsync_ReturnsTheClientsAnswersDropsAndWaitsAfterTheCursor()
    {
        var clientIp = $"203.0.113.{Random.Shared.Next(1, 254)}-{Unique.String(6)}";
        var now = DateTimeOffset.UtcNow;
        var records = new[]
        {
            Record(clientIp, "a.example.test", "/1", now.AddMinutes(-5), RequestOutcome.Hit),
            Record(clientIp, "a.example.test", "/2", now.AddMinutes(-4), RequestOutcome.Static),
            Record(clientIp, "a.example.test", "/3", now.AddMinutes(-3), RequestOutcome.Abandoned),
            Record(clientIp, "a.example.test", "/4", now.AddMinutes(-2), RequestOutcome.Waiting),
            Record(clientIp + "0", "a.example.test", "/5", now.AddMinutes(-1), RequestOutcome.Generated),
            Record(clientIp, "a.example.test", "/6", now, RequestOutcome.Noise),
        };
        await using (var scope = Database.CreateScope())
        {
            await scope
                .ServiceProvider.GetRequiredService<IRequestRepository>()
                .AddRangeAsync(records, CancellationToken.None);
        }

        await using var readScope = Database.CreateScope();
        var repository = readScope.ServiceProvider.GetRequiredService<IRequestRepository>();
        var all = await repository.GetTimingsAsync(clientIp, 0, 10, CancellationToken.None);
        var afterFirst = await repository.GetTimingsAsync(clientIp, all[0].Id, 1, CancellationToken.None);
        var clients = await repository.GetClientIpsAsync(CancellationToken.None);

        CollectionAssert.AreEqual(
            new[] { RequestOutcome.Hit, RequestOutcome.Abandoned, RequestOutcome.Waiting, RequestOutcome.Noise },
            all.Select(x => x.Outcome).ToArray()
        );
        Assert.AreEqual(records[2].Id, afterFirst.Single().Id);
        Assert.AreEqual((5, 200), (all[0].DurationMs, all[0].ResponseStatus));
        CollectionAssert.IsSubsetOf(new[] { clientIp, clientIp + "0" }, clients);
    }

    [TestMethod]
    public async Task GetClientOrDefaultAsync_SummarizesOnlyThatClient()
    {
        var clientIp = $"192.0.2.{Random.Shared.Next(1, 254)}-{Unique.String(6)}";
        var now = DateTimeOffset.UtcNow;
        await using (var scope = Database.CreateScope())
        {
            await scope
                .ServiceProvider.GetRequiredService<IRequestRepository>()
                .AddRangeAsync(
                    [
                        Record(clientIp, "a.example.test", "/.env", now.AddDays(-3), RequestOutcome.Generated),
                        Record(clientIp, "a.example.test", "/.env", now.AddMinutes(-1), RequestOutcome.Hit, "curl/8.4"),
                        Record(clientIp + "-other", "b.example.test", "/", now, RequestOutcome.Static),
                    ],
                    CancellationToken.None
                );
        }

        await using var readScope = Database.CreateScope();
        var repository = readScope.ServiceProvider.GetRequiredService<IRequestRepository>();
        var client = await repository.GetClientOrDefaultAsync(clientIp, CancellationToken.None);
        var unknown = await repository.GetClientOrDefaultAsync(clientIp + "-unknown", CancellationToken.None);

        Assert.IsNotNull(client);
        Assert.AreEqual(2, client.Requests);
        Assert.AreEqual(1, client.Hosts);
        Assert.AreEqual(1, client.Targets);
        Assert.AreEqual(now.AddDays(-3).ToUnixTimeMilliseconds(), client.FirstSeenAt.ToUnixTimeMilliseconds());
        Assert.AreEqual(now.AddMinutes(-1).ToUnixTimeMilliseconds(), client.LastSeenAt.ToUnixTimeMilliseconds());
        Assert.AreEqual("curl/8.4", client.LastUserAgent);
        Assert.IsNull(unknown);
    }

    [TestMethod]
    public async Task DeleteReceivedBeforeAsync_RemovesOnlyOldRecords()
    {
        var clientIp = $"203.0.113.{Random.Shared.Next(1, 254)}-{Unique.String(6)}";
        var now = DateTimeOffset.UtcNow;
        await using (var scope = Database.CreateScope())
        {
            var repository = scope.ServiceProvider.GetRequiredService<IRequestRepository>();
            await repository.AddRangeAsync(
                [
                    Record(clientIp, "old.example.test", "/", now.AddYears(-20), RequestOutcome.Static),
                    Record(clientIp, "new.example.test", "/", now, RequestOutcome.Static),
                ],
                CancellationToken.None
            );
            await repository.DeleteReceivedBeforeAsync(now.AddYears(-10), CancellationToken.None);
        }

        await using var readScope = Database.CreateScope();
        var left = await readScope
            .ServiceProvider.GetRequiredService<IRequestRepository>()
            .GetPageAsync(
                clientIp,
                null,
                null,
                null,
                null,
                null,
                null,
                null,
                null,
                null,
                RequestOrder.ReceivedAt,
                SortDirection.Desc,
                0,
                10,
                CancellationToken.None
            );
        CollectionAssert.AreEqual(new[] { "new.example.test" }, left.Select(x => x.Host).ToArray());
    }

    [TestMethod]
    public async Task DeleteAsync_RemovesTheAskedOnesWithTheirHoneytokens()
    {
        var clientIp = $"203.0.113.{Random.Shared.Next(1, 254)}-{Unique.String(6)}";
        var now = DateTimeOffset.UtcNow;
        var gone = Record(clientIp, "gone.example.test", "/", now, RequestOutcome.Hit);
        var kept = Record(clientIp, "kept.example.test", "/", now, RequestOutcome.Hit);
        await using var scope = Database.CreateScope();
        var repository = scope.ServiceProvider.GetRequiredService<IRequestRepository>();
        var honeytokens = scope.ServiceProvider.GetRequiredService<IHoneytokenRepository>();
        await repository.AddRangeAsync([gone, kept], CancellationToken.None);
        var honeytoken = new Honeytoken
        {
            Value = Unique.String(20),
            Fields = HoneytokenFields.All,
            CreatedAt = now,
        };
        Assert.IsTrue(await honeytokens.TryAddAsync(honeytoken, CancellationToken.None));
        await honeytokens.AddFoundAsync(
            [
                .. new[] { gone, kept }.Select(x => new RequestHoneytoken
                {
                    RequestId = x.Id,
                    HoneytokenId = honeytoken.Id,
                    Found = HoneytokenFields.Path,
                }),
            ],
            CancellationToken.None
        );

        var deleted = await repository.DeleteAsync([gone.Id, long.MaxValue], CancellationToken.None);

        Assert.AreEqual(1, deleted);
        var left = await repository.GetPageAsync(
            clientIp,
            null,
            null,
            null,
            null,
            null,
            null,
            null,
            null,
            null,
            RequestOrder.ReceivedAt,
            SortDirection.Desc,
            0,
            10,
            CancellationToken.None
        );
        CollectionAssert.AreEqual(new[] { kept.Id }, left.Select(x => x.Id).ToArray());
        var activity = await honeytokens.GetActivityAsync([honeytoken.Id], CancellationToken.None);
        Assert.AreEqual(1, activity.Single().Requests);
    }

    [TestMethod]
    public async Task UpdateRangeAsync_SomeDeletedMeanwhile_SavesTheRest()
    {
        var clientIp = $"203.0.113.{Random.Shared.Next(1, 254)}-{Unique.String(6)}";
        var now = DateTimeOffset.UtcNow;
        RequestRecord[] records =
        [
            .. Enumerable
                .Range(0, 5)
                .Select(x => Record(clientIp, $"{x}.example.test", "/", now, RequestOutcome.Waiting)),
        ];
        await using var scope = Database.CreateScope();
        var repository = scope.ServiceProvider.GetRequiredService<IRequestRepository>();
        await repository.AddRangeAsync(records, CancellationToken.None);
        await repository.DeleteAsync([records[1].Id, records[3].Id], CancellationToken.None);
        foreach (var record in records)
            record.Outcome = RequestOutcome.Generated;

        await repository.UpdateRangeAsync(records, CancellationToken.None);

        var left = await repository.GetPageAsync(
            clientIp,
            null,
            null,
            null,
            null,
            null,
            null,
            null,
            null,
            null,
            RequestOrder.ReceivedAt,
            SortDirection.Desc,
            0,
            10,
            CancellationToken.None
        );
        CollectionAssert.AreEquivalent(
            new[] { records[0].Id, records[2].Id, records[4].Id },
            left.Select(x => x.Id).ToArray()
        );
        Assert.IsTrue(left.All(x => x.Outcome == RequestOutcome.Generated));
    }

    [TestMethod]
    public async Task GetBreakdownAsync_GroupsTheFilteredRequests()
    {
        var clientIp = $"198.51.100.{Random.Shared.Next(1, 254)}-{Unique.String(6)}";
        var hour = new DateTimeOffset(2026, 11, 18, 10, 0, 0, TimeSpan.Zero);
        await using (var scope = Database.CreateScope())
        {
            await scope
                .ServiceProvider.GetRequiredService<IRequestRepository>()
                .AddRangeAsync(
                    [
                        Record(clientIp, "a.example.test", "/.env", hour.AddMinutes(5), RequestOutcome.Generated),
                        Record(
                            clientIp,
                            "a.example.test",
                            "/.env",
                            hour.AddMinutes(50),
                            RequestOutcome.Hit,
                            "curl/8.4"
                        ),
                        Record(
                            clientIp,
                            "b.example.test",
                            "/.env",
                            hour.AddHours(1).AddMinutes(5),
                            RequestOutcome.Hit,
                            "curl/8.4"
                        ),
                        Record(clientIp, "b.example.test", "/wp-login.php", hour.AddHours(3), RequestOutcome.Static),
                    ],
                    CancellationToken.None
                );
        }

        await using var readScope = Database.CreateScope();
        var repository = readScope.ServiceProvider.GetRequiredService<IRequestRepository>();
        var byPath = await repository.GetBreakdownAsync(
            clientIp,
            null,
            null,
            null,
            null,
            null,
            null,
            null,
            null,
            null,
            RequestDimension.Path,
            10,
            CancellationToken.None
        );
        var byHour = await repository.GetBreakdownAsync(
            clientIp,
            null,
            null,
            null,
            null,
            null,
            null,
            null,
            null,
            null,
            RequestDimension.Hour,
            10,
            CancellationToken.None
        );
        var byOutcome = await repository.GetBreakdownAsync(
            clientIp,
            null,
            null,
            null,
            null,
            null,
            null,
            null,
            null,
            null,
            RequestDimension.Outcome,
            1,
            CancellationToken.None
        );
        var curl = await repository.CountAsync(
            clientIp,
            null,
            null,
            null,
            null,
            null,
            null,
            "CURL",
            null,
            null,
            null,
            CancellationToken.None
        );
        var window = await repository.CountAsync(
            clientIp,
            null,
            null,
            null,
            null,
            null,
            "get",
            null,
            hour.AddMinutes(30),
            hour.AddHours(2),
            null,
            CancellationToken.None
        );

        Assert.AreEqual(
            new RequestBucket
            {
                Key = "/.env",
                Requests = 3,
                Clients = 1,
                FirstSeenAt = hour.AddMinutes(5),
                LastSeenAt = hour.AddHours(1).AddMinutes(5),
            },
            byPath[0]
        );
        Assert.AreEqual("/wp-login.php", byPath[1].Key);
        CollectionAssert.AreEqual(
            new[] { ("2026-11-18 10:00", 2), ("2026-11-18 11:00", 1), ("2026-11-18 13:00", 1) },
            byHour.Select(x => (x.Key, x.Requests)).ToArray()
        );
        Assert.AreEqual(new[] { "hit" }.Single(), byOutcome.Single().Key);
        Assert.AreEqual(2, curl);
        Assert.AreEqual(2, window);
    }

    [TestMethod]
    public async Task GetPageAsync_FiltersByAnyOfTheMethodsInAnyCase()
    {
        var clientIp = $"198.51.100.{Random.Shared.Next(1, 254)}-{Unique.String(6)}";
        var now = DateTimeOffset.UtcNow;
        var lower = Record(clientIp, "a.example.test", "/lower", now.AddMinutes(-2), RequestOutcome.Static);
        lower.Method = "propfind";
        var upper = Record(clientIp, "a.example.test", "/upper", now.AddMinutes(-1), RequestOutcome.Static);
        upper.Method = "PROPFIND";
        var post = Record(clientIp, "a.example.test", "/post", now, RequestOutcome.Static);
        post.Method = "POST";
        await using (var scope = Database.CreateScope())
        {
            await scope
                .ServiceProvider.GetRequiredService<IRequestRepository>()
                .AddRangeAsync(
                    [lower, upper, post, Record(clientIp, "a.example.test", "/get", now, RequestOutcome.Static)],
                    CancellationToken.None
                );
        }

        await using var readScope = Database.CreateScope();
        var repository = readScope.ServiceProvider.GetRequiredService<IRequestRepository>();
        var page = await repository.GetPageAsync(
            clientIp,
            null,
            null,
            null,
            null,
            null,
            " PropFind , post",
            null,
            null,
            null,
            RequestOrder.ReceivedAt,
            SortDirection.Desc,
            0,
            10,
            CancellationToken.None
        );

        CollectionAssert.AreEqual(new[] { "/post", "/upper", "/lower" }, page.Select(x => x.Target).ToArray());
    }

    [TestMethod]
    public async Task FilterByOutcomes_TakesAnyOfThemAndNarrowsByTheRest()
    {
        var clientIp = $"198.51.100.{Random.Shared.Next(1, 254)}-{Unique.String(6)}";
        var now = DateTimeOffset.UtcNow;
        await using (var scope = Database.CreateScope())
        {
            await scope
                .ServiceProvider.GetRequiredService<IRequestRepository>()
                .AddRangeAsync(
                    [
                        Record(clientIp, "a.example.test", "/hit", now.AddMinutes(-4), RequestOutcome.Hit),
                        Record(clientIp, "b.example.test", "/hit", now.AddMinutes(-3), RequestOutcome.Hit),
                        Record(clientIp, "a.example.test", "/noise", now.AddMinutes(-2), RequestOutcome.Noise),
                        Record(clientIp, "a.example.test", "/static", now.AddMinutes(-1), RequestOutcome.Static),
                    ],
                    CancellationToken.None
                );
        }

        await using var readScope = Database.CreateScope();
        var repository = readScope.ServiceProvider.GetRequiredService<IRequestRepository>();
        RequestOutcome[] outcomes = [RequestOutcome.Noise, RequestOutcome.Hit];
        var page = await repository.GetPageAsync(
            clientIp,
            "a.example",
            null,
            outcomes,
            null,
            null,
            null,
            null,
            null,
            null,
            RequestOrder.ReceivedAt,
            SortDirection.Desc,
            0,
            10,
            CancellationToken.None
        );
        var counted = await repository.CountAsync(
            clientIp,
            null,
            null,
            outcomes,
            null,
            null,
            null,
            null,
            null,
            null,
            null,
            CancellationToken.None
        );
        var groups = await repository.GetBreakdownAsync(
            clientIp,
            null,
            null,
            outcomes,
            null,
            null,
            null,
            null,
            null,
            null,
            RequestDimension.Outcome,
            10,
            CancellationToken.None
        );

        CollectionAssert.AreEqual(new[] { "/noise", "/hit" }, page.Select(x => x.Target).ToArray());
        Assert.AreEqual(3, counted);
        CollectionAssert.AreEqual(
            new[] { ("hit", 2), ("noise", 1) },
            groups.Select(x => (x.Key, x.Requests)).ToArray()
        );
    }

    private static RequestRecord Record(
        string clientIp,
        string host,
        string target,
        DateTimeOffset receivedAt,
        RequestOutcome outcome,
        string? userAgent = null
    )
    {
        return new RequestRecord
        {
            ReceivedAt = receivedAt,
            ClientIp = clientIp,
            Method = "GET",
            Host = host,
            Target = target,
            UserAgent = userAgent ?? "Mozilla/5.0",
            Headers = "User-Agent: Mozilla/5.0\n",
            Outcome = outcome,
            ResponseStatus = 200,
            DurationMs = 5,
            Instance = "test",
        };
    }
}
