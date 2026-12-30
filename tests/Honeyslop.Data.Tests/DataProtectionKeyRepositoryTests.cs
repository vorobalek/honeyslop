using Honeyslop.Data.Entities;
using Honeyslop.Data.Repositories;
using Honeyslop.Tests;
using Microsoft.Extensions.DependencyInjection;

namespace Honeyslop.Data.Tests;

[TestClass]
[TestCategory("Integration")]
public sealed class DataProtectionKeyRepositoryTests : DatabaseTests
{
    private static readonly TimeSpan Lifetime = TimeSpan.FromDays(90);
    private static readonly DateTimeOffset Start = new(2026, 12, 1, 0, 0, 0, TimeSpan.Zero);

    [TestMethod]
    public void TryAdd_StoresAKeyOnlyWhenNoStoredKeyIsValidAtItsActivation()
    {
        var first = Key(Start);
        var concurrent = Key(Start.AddSeconds(1));
        var successor = Key(Start + Lifetime);
        var revocation = new DataProtectionKey
        {
            FriendlyName = $"revocation-{Unique.String(8)}",
            Xml = "<revocation />"
        };

        var added = new[]
        {
            TryAdd(first), TryAdd(concurrent), TryAdd(successor), TryAdd(revocation)
        };

        CollectionAssert.AreEqual(new[]
        {
            true, false, true, true
        }, added);
        var stored = GetAll();
        CollectionAssert.AreEqual(
            new[]
            {
                first.FriendlyName, successor.FriendlyName, revocation.FriendlyName
            },
            stored.Select(x => x.FriendlyName).ToArray());
        CollectionAssert.AreEqual(stored.OrderBy(x => x.Id).ToArray(), stored.ToArray());
    }

    [TestMethod]
    public async Task TryAdd_LetsInOnlyOneOfKeysStoredAtTheSameTime()
    {
        var keys = Enumerable.Range(0, 4).Select(i => Key(Start.AddMilliseconds(i))).ToArray();
        var go = new TaskCompletionSource();

        var adding = keys.Select(key => Task.Run(async () =>
        {
            await go.Task;
            return TryAdd(key);
        })).ToArray();
        go.SetResult();
        var added = await Task.WhenAll(adding);

        Assert.AreEqual(1, added.Count(x => x));
        Assert.HasCount(1, GetAll());
    }

    private static DataProtectionKey Key(DateTimeOffset activation)
    {
        return new DataProtectionKey
        {
            FriendlyName = $"key-{Unique.String(8)}",
            Xml = "<key />",
            ActivationDate = activation,
            ExpirationDate = activation + Lifetime
        };
    }

    private bool TryAdd(DataProtectionKey key)
    {
        using var scope = Database.CreateScope();
        return scope.ServiceProvider.GetRequiredService<IDataProtectionKeyRepository>().TryAdd(key);
    }

    private IReadOnlyList<DataProtectionKey> GetAll()
    {
        using var scope = Database.CreateScope();
        return scope.ServiceProvider.GetRequiredService<IDataProtectionKeyRepository>().GetAll();
    }
}