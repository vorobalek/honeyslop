using System.Security.Cryptography;
using System.Text;
using Honeyslop.Data.Entities;
using Honeyslop.Data.Enums;
using Honeyslop.Data.Repositories;
using Microsoft.Extensions.DependencyInjection;
using Npgsql;

namespace Honeyslop.Data.Tests;

[TestClass]
[TestCategory("Integration")]
public sealed class HoneytokenRepositoryTests : DatabaseTests
{
    private const string Value = "k3y/Zq81vv0Lm";

    [TestMethod]
    public async Task TryAddAsync_SameValueTwice_IsRefused()
    {
        await using var scope = Database.CreateScope();
        var repository = Honeytokens(scope);

        Assert.IsTrue(await repository.TryAddAsync(Token(), CancellationToken.None));
        Assert.IsFalse(await repository.TryAddAsync(Token(), CancellationToken.None));
        Assert.IsNotNull(await repository.GetByValueOrDefaultAsync(Value, CancellationToken.None));
    }

    [TestMethod]
    public async Task SearchPastAsync_FindsTheLoggedRequestsPageByPage()
    {
        await using var scope = Database.CreateScope();
        var repository = Honeytokens(scope);
        var requests = await LogAsync(
            scope,
            Request("/?key=k3y%2FZq81vv0Lm"),
            Request("/other"),
            Request("/", "Authorization: Basic " + Convert.ToBase64String("root:k3y/Zq81vv0Lm"u8)),
            Request("/Zq81vv0Lm"),
            Request("/", body: "k3y/Zq81vv0Lm"),
            Request("/", "Cookie: session=…", cookies: "session=k3y/Zq81vv0Lm")
        );
        var token = Token();
        await repository.TryAddAsync(token, CancellationToken.None);

        var pages = 0;
        while (await repository.SearchPastAsync(2, CancellationToken.None))
            pages++;

        var activity = (await repository.GetActivityAsync([token.Id], CancellationToken.None)).Single();
        Assert.AreEqual(5, pages);
        Assert.IsNull(activity.Honeytoken.SearchBelowId);
        Assert.AreEqual(4, activity.Requests);
        CollectionAssert.AreEqual(
            new[] { requests[5], requests[4], requests[2], requests[0] },
            await HavingAsync(scope, token.Id)
        );
        Assert.AreEqual(
            HoneytokenFields.Headers,
            (await repository.GetFoundAsync([requests[2]], CancellationToken.None)).Single().Found
        );
    }

    [TestMethod]
    public async Task SetFieldsAsync_ChangesWhichRequestsHaveItAtOnce()
    {
        await using var scope = Database.CreateScope();
        var repository = Honeytokens(scope);
        var requests = await LogAsync(scope, Request("/a"), Request("/b"));
        var token = Token();
        await repository.TryAddAsync(token, CancellationToken.None);
        await repository.AddFoundAsync(
            [
                Found(requests[0], token.Id, HoneytokenFields.Cookies),
                Found(requests[1], token.Id, HoneytokenFields.Body | HoneytokenFields.Query),
            ],
            CancellationToken.None
        );

        await repository.SetFieldsAsync([token.Id], HoneytokenFields.Body, CancellationToken.None);
        CollectionAssert.AreEqual(new[] { requests[1] }, await HavingAsync(scope, token.Id));
        Assert.IsEmpty(await repository.GetFoundAsync([requests[0]], CancellationToken.None));

        Assert.AreEqual(
            (requests[1], Value, HoneytokenFields.Body),
            (await repository.GetFoundAsync(requests, CancellationToken.None))
                .Select(x => (x.RequestId, x.Value, x.Found))
                .Single()
        );

        await repository.SetFieldsAsync([token.Id], HoneytokenFields.All, CancellationToken.None);
        CollectionAssert.AreEqual(new[] { requests[1], requests[0] }, await HavingAsync(scope, token.Id));
    }

    [TestMethod]
    public async Task GetPossibleInRequestAsync_ThoseFoundAndThoseNotSearchedForYet()
    {
        await using var scope = Database.CreateScope();
        var repository = Honeytokens(scope);
        var requests = await LogAsync(scope, Request("/a"), Request("/b"));
        var (found, absent, unsearched) = (Token("found-value"), Token("absent-value"), Token("unsearched-value"));
        (found.SearchBelowId, absent.SearchBelowId, unsearched.SearchBelowId) = (null, null, requests[1]);
        foreach (var token in new[] { found, absent, unsearched })
            await repository.TryAddAsync(token, CancellationToken.None);
        await repository.AddFoundAsync([Found(requests[1], found.Id, HoneytokenFields.Path)], CancellationToken.None);

        CollectionAssert.AreEqual(
            new[] { unsearched.Id },
            (await repository.GetPossibleInRequestAsync(requests[0], CancellationToken.None))
                .Select(x => x.Id)
                .ToArray()
        );
        CollectionAssert.AreEqual(
            new[] { found.Id },
            (await repository.GetPossibleInRequestAsync(requests[1], CancellationToken.None))
                .Select(x => x.Id)
                .ToArray()
        );
    }

    [TestMethod]
    public async Task GetPossibleInEntryAsync_ThoseOfTheRequestAtOnceAndThoseOfTheResponseOnceThereIsOne()
    {
        await using var scope = Database.CreateScope();
        var repository = Honeytokens(scope);
        var (asked, answered, absent) = (Token("asked-value"), Token("answered-value"), Token("absent-value"));
        foreach (var token in new[] { asked, answered, absent })
        {
            token.SearchEntriesBelowId = null;
            await repository.TryAddAsync(token, CancellationToken.None);
        }

        var entry = Entry("/?q=asked%2Dvalue");
        await scope.Repository().TryAddAsync(entry, CancellationToken.None);
        CollectionAssert.AreEqual(new[] { asked.Id }, await InEntryAsync(entry.Id));

        await using (var worker = Database.CreateScope())
        {
            var now = DateTimeOffset.UtcNow;
            Assert.AreEqual(
                entry.Id,
                await worker.Repository().TryClaimNextAsync("test", now, now, now, now, CancellationToken.None)
            );
            Assert.IsTrue(
                await worker
                    .Repository()
                    .CompleteAsync(
                        new Entry
                        {
                            Id = entry.Id,
                            ResponseStatus = 200,
                            ResponseBody = Convert.ToBase64String("key: answered-value"u8),
                        },
                        "test",
                        now,
                        CancellationToken.None
                    )
            );
        }

        CollectionAssert.AreEqual(new[] { asked.Id, answered.Id }, await InEntryAsync(entry.Id));

        var replacement = Entry("/?q=asked%2Dvalue");
        replacement.ResponseHeaders = [new ResponseHeader { Name = "X-Key", Value = "absent-value" }];
        Assert.IsTrue(
            await scope.Repository().TryReplaceAsync([replacement], DateTimeOffset.UtcNow, CancellationToken.None)
        );
        CollectionAssert.AreEqual(new[] { asked.Id, absent.Id }, await InEntryAsync(replacement.Id));

        async Task<long[]> InEntryAsync(long id)
        {
            return [.. (await repository.GetPossibleInEntryAsync(id, CancellationToken.None)).Select(x => x.Id)];
        }
    }

    [TestMethod]
    public async Task SearchPastAsync_FindsTheStoredEntriesPageByPage()
    {
        await using var scope = Database.CreateScope();
        var repository = Honeytokens(scope);
        Entry[] entries = [Entry("/a?key=k3y%2FZq81vv0Lm"), Entry("/b"), Entry("/c?key=" + Value)];
        foreach (var entry in entries)
            await scope.Repository().TryAddAsync(entry, CancellationToken.None);
        var token = Token();
        await repository.TryAddAsync(token, CancellationToken.None);
        Assert.HasCount(1, await repository.GetPossibleInEntryAsync(entries[1].Id, CancellationToken.None));

        while (await repository.SearchPastAsync(2, CancellationToken.None)) { }

        Assert.HasCount(1, await repository.GetPossibleInEntryAsync(entries[0].Id, CancellationToken.None));
        Assert.IsEmpty(await repository.GetPossibleInEntryAsync(entries[1].Id, CancellationToken.None));
        Assert.HasCount(1, await repository.GetPossibleInEntryAsync(entries[2].Id, CancellationToken.None));
    }

    [TestMethod]
    public async Task ExpireMatchingAsync_ByHoneytoken_LeavesTheOthers()
    {
        await using var scope = Database.CreateScope();
        var (token, other) = (Token(), Token("other-value"));
        foreach (var honeytoken in new[] { token, other })
            await Honeytokens(scope).TryAddAsync(honeytoken, CancellationToken.None);
        Entry[] entries =
        [
            Entry("/a?key=" + Value),
            Entry("/b?key=" + Value),
            Entry("/a?key=other-value"),
            Entry("/a"),
            Entry("/a?keys=other-value," + Value),
        ];
        foreach (var entry in entries)
            await scope.Repository().TryAddAsync(entry, CancellationToken.None);

        CollectionAssert.AreEqual(Ids(4, 1, 0), await ServedAsync(token.Id));
        CollectionAssert.AreEqual(Ids(4, 2), await ServedAsync(other.Id));

        Assert.AreEqual(2, await ExpireAsync("/a", token.Id));
        CollectionAssert.AreEqual(Ids(3, 2, 1), await ServedAsync(null));
        Assert.AreEqual(1, await ExpireAsync(null, token.Id));
        CollectionAssert.AreEqual(Ids(3, 2), await ServedAsync(null));
        Assert.AreEqual(0, await ExpireAsync(null, token.Id));
        Assert.AreEqual(0, await ExpireAsync(null, long.MaxValue));
        CollectionAssert.AreEqual(Ids(3, 2), await ServedAsync(null));

        long[] Ids(params int[] indexes)
        {
            return [.. indexes.Select(x => entries[x].Id)];
        }

        Task<int> ExpireAsync(string? target, long honeytokenId)
        {
            return scope
                .Repository()
                .ExpireMatchingAsync(
                    null,
                    target,
                    null,
                    null,
                    honeytokenId,
                    DateTimeOffset.UtcNow,
                    CancellationToken.None
                );
        }

        async Task<long[]> ServedAsync(long? honeytokenId)
        {
            var page = await scope
                .Repository()
                .GetPageAsync(
                    null,
                    null,
                    null,
                    null,
                    honeytokenId,
                    EntryOrder.Id,
                    SortDirection.Desc,
                    0,
                    10,
                    CancellationToken.None
                );
            Assert.AreEqual(
                page.Length,
                await scope.Repository().CountAsync(null, null, null, null, honeytokenId, CancellationToken.None)
            );
            return [.. page.Select(x => x.Id)];
        }
    }

    [TestMethod]
    public async Task AddFoundAsync_FoundAlreadyOrDeletedMeanwhile_IsPassedOver()
    {
        await using var scope = Database.CreateScope();
        var repository = Honeytokens(scope);
        var requests = await LogAsync(scope, Request("/a"));
        var token = Token();
        await repository.TryAddAsync(token, CancellationToken.None);
        var found = Found(requests[0], token.Id, HoneytokenFields.Path);

        await repository.AddFoundAsync([found], CancellationToken.None);
        await repository.AddFoundAsync(
            [
                found,
                Found(requests[0], token.Id + 1, HoneytokenFields.Path),
                Found(requests[0] + 1, token.Id, HoneytokenFields.Path),
            ],
            CancellationToken.None
        );

        Assert.AreEqual(1, (await repository.GetActivityAsync([token.Id], CancellationToken.None)).Single().Requests);
    }

    [TestMethod]
    public async Task DeletedTokensAndRequests_LeaveNothingBehind()
    {
        await using var scope = Database.CreateScope();
        var repository = Honeytokens(scope);
        var requests = await LogAsync(scope, Request("/a"));
        var token = Token();
        await repository.TryAddAsync(token, CancellationToken.None);
        await repository.AddFoundAsync([Found(requests[0], token.Id, HoneytokenFields.Path)], CancellationToken.None);

        await scope
            .ServiceProvider.GetRequiredService<IRequestRepository>()
            .DeleteReceivedBeforeAsync(DateTimeOffset.UtcNow.AddDays(1), CancellationToken.None);
        Assert.AreEqual(0, (await repository.GetActivityAsync([token.Id], CancellationToken.None)).Single().Requests);
        Assert.AreEqual(1, await repository.DeleteAsync([token.Id], CancellationToken.None));
        Assert.AreEqual(0, await repository.CountAsync(null, CancellationToken.None));
    }

    [TestMethod]
    public async Task GetPageAsync_SearchesAndSorts()
    {
        await using var scope = Database.CreateScope();
        var repository = Honeytokens(scope);
        var requests = await LogAsync(scope, Request("/a"));
        var (quiet, busy) = (Token("quiet_100%"), Token("busy_value"));
        await repository.TryAddAsync(busy, CancellationToken.None);
        await repository.TryAddAsync(quiet, CancellationToken.None);
        await repository.AddFoundAsync([Found(requests[0], busy.Id, HoneytokenFields.Path)], CancellationToken.None);

        var newest = await repository.GetPageAsync(
            null,
            HoneytokenOrder.Id,
            SortDirection.Desc,
            0,
            10,
            CancellationToken.None
        );
        CollectionAssert.AreEqual(new[] { quiet.Id, busy.Id }, newest.Select(x => x.Honeytoken.Id).ToArray());
        foreach (var order in new[] { HoneytokenOrder.Requests, HoneytokenOrder.LastSeenAt })
            Assert.AreEqual(
                busy.Id,
                (await repository.GetPageAsync(null, order, SortDirection.Desc, 0, 1, CancellationToken.None))
                    .Single()
                    .Honeytoken.Id
            );
        Assert.AreEqual(1, await repository.CountAsync("100%", CancellationToken.None));
    }

    [TestMethod]
    public async Task Changes_AreAnnounced()
    {
        await using var connection = new NpgsqlConnection(Database.ConnectionString);
        await connection.OpenAsync();
        var received = 0;
        connection.Notification += (_, _) => received++;
        await using (var command = new NpgsqlCommand("listen honeyslop_honeytokens", connection))
        {
            await command.ExecuteNonQueryAsync();
        }

        await using var scope = Database.CreateScope();
        var token = Token();
        await Honeytokens(scope).TryAddAsync(token, CancellationToken.None);
        var requests = await LogAsync(scope, Request("/a"));
        await Honeytokens(scope)
            .AddFoundAsync([Found(requests[0], token.Id, HoneytokenFields.Path)], CancellationToken.None);

        using var timeout = new CancellationTokenSource(TimeSpan.FromSeconds(10));
        while (received < 2)
            await connection.WaitAsync(timeout.Token);

        await scope.Repository().TryAddAsync(Entry("/" + Value), CancellationToken.None);
        while (received < 3)
            await connection.WaitAsync(timeout.Token);
    }

    private static IHoneytokenRepository Honeytokens(AsyncServiceScope scope)
    {
        return scope.ServiceProvider.GetRequiredService<IHoneytokenRepository>();
    }

    private static async Task<long[]> LogAsync(AsyncServiceScope scope, params RequestRecord[] requests)
    {
        foreach (var request in requests)
            await scope
                .ServiceProvider.GetRequiredService<IRequestRepository>()
                .AddRangeAsync([request], CancellationToken.None);
        return [.. requests.Select(x => x.Id)];
    }

    private static async Task<long[]> HavingAsync(AsyncServiceScope scope, long honeytokenId)
    {
        var repository = scope.ServiceProvider.GetRequiredService<IRequestRepository>();
        var page = await repository.GetPageAsync(
            null,
            null,
            null,
            null,
            null,
            honeytokenId,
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
        Assert.AreEqual(
            page.Length,
            await repository.CountAsync(
                null,
                null,
                null,
                null,
                null,
                honeytokenId,
                null,
                null,
                null,
                null,
                null,
                CancellationToken.None
            )
        );
        return [.. page.Select(x => x.Id)];
    }

    private static Honeytoken Token(string value = Value)
    {
        return new Honeytoken
        {
            Value = value,
            Fields = HoneytokenFields.All,
            CreatedAt = DateTimeOffset.UtcNow,
            SearchBelowId = Honeytoken.NothingSearched,
            SearchEntriesBelowId = Honeytoken.NothingSearched,
        };
    }

    private static Entry Entry(string target)
    {
        var now = DateTimeOffset.UtcNow;
        return new Entry
        {
            KeyHash = SHA256.HashData(Encoding.UTF8.GetBytes(target)),
            Method = "GET",
            Host = "a.example",
            Target = target,
            CreatedAt = now,
            UpdatedAt = now,
        };
    }

    private static RequestHoneytoken Found(long requestId, long honeytokenId, HoneytokenFields found)
    {
        return new RequestHoneytoken
        {
            RequestId = requestId,
            HoneytokenId = honeytokenId,
            Found = found,
        };
    }

    private static RequestRecord Request(
        string target,
        string? headers = null,
        string? body = null,
        string? cookies = null
    )
    {
        return new RequestRecord
        {
            ReceivedAt = DateTimeOffset.UtcNow,
            ClientIp = "192.0.2.1",
            Method = "GET",
            Host = "a.example",
            Target = target,
            Headers = headers,
            Cookies = cookies,
            Body = body,
        };
    }
}
