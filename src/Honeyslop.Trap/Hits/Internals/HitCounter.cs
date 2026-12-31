using System.Collections.Concurrent;

namespace Honeyslop.Trap.Hits.Internals;

internal sealed class HitCounter : IHitCounter
{
    private readonly ConcurrentDictionary<long, HitBatch> _batches = new();

    public void Add(long entryId, DateTimeOffset hitAt)
    {
        Add(new HitBatch(entryId, 1, hitAt));
    }

    public void Return(IEnumerable<HitBatch> batches)
    {
        foreach (var batch in batches)
            Add(batch);
    }

    public IReadOnlyCollection<HitBatch> Drain()
    {
        var drained = new List<HitBatch>();
        foreach (var entryId in _batches.Keys)
            if (_batches.TryRemove(entryId, out var batch))
                drained.Add(batch);
        return drained;
    }

    private void Add(HitBatch added)
    {
        _batches.AddOrUpdate(
            added.EntryId,
            static (_, x) => x,
            static (_, batch, x) =>
                batch with
                {
                    Count = batch.Count + x.Count,
                    LastHitAt = x.LastHitAt > batch.LastHitAt ? x.LastHitAt : batch.LastHitAt,
                },
            added
        );
    }
}
