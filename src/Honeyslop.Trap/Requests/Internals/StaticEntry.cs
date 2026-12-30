using Honeyslop.Data.Repositories;
using Honeyslop.Data.Requests;

namespace Honeyslop.Trap.Requests.Internals;

internal sealed class StaticEntry(IServiceScopeFactory serviceScopeFactory) : IStaticEntry
{
    private Found? _found;

    // The entry may be replaced or expire; its key stays the same, so whatever has that key now is served.
    public async ValueTask<EntryKey?> FindKeyAsync(long entryId, CancellationToken cancellationToken)
    {
        var found = _found;
        if (found?.EntryId == entryId)
            return found.Key;
        await using var asyncScope = serviceScopeFactory.CreateAsyncScope();
        var entry = await asyncScope
            .ServiceProvider
            .GetRequiredService<IEntryRepository>()
            .GetByIdOrDefaultAsync(entryId, cancellationToken);
        if (entry is null)
            return null;
        found = new Found(
            entryId,
            entry is { ForStatic: false, Method: { } method, Host: { } host, Target: { } target }
                ? new RequestKey(method, host, target, entry.KeyHash)
                : new EntryKey(entry.KeyHash));
        _found = found;
        return found.Key;
    }

    private sealed record Found(long EntryId, EntryKey Key);
}