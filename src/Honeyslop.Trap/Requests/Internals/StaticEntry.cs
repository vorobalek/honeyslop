using Honeyslop.Data.Repositories;
using Honeyslop.Data.Requests;

namespace Honeyslop.Trap.Requests.Internals;

internal sealed class StaticEntry(IServiceScopeFactory serviceScopeFactory) : IStaticEntry
{
    private Found? _found;

    // The entry may be replaced or expire; its request stays the same, so whatever answers that request now is served.
    public async ValueTask<EntryKey?> FindRequestAsync(long entryId, CancellationToken cancellationToken)
    {
        var found = _found;
        if (found?.EntryId == entryId)
            return found.Request;
        await using var asyncScope = serviceScopeFactory.CreateAsyncScope();
        var entry = await asyncScope
            .ServiceProvider
            .GetRequiredService<IEntryRepository>()
            .GetByIdOrDefaultAsync(entryId, cancellationToken);
        if (entry is null)
            return null;
        found = new Found(entryId, new EntryKey(entry.Method, entry.Host, entry.Target, entry.KeyHash));
        _found = found;
        return found.Request;
    }

    private sealed record Found(long EntryId, EntryKey Request);
}