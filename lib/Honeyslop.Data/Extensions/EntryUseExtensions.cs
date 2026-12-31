using Honeyslop.Data.Entities;

namespace Honeyslop.Data.Extensions;

public static class EntryUseExtensions
{
    extension(IQueryable<Entry> query)
    {
        internal IQueryable<Entry> UnusedSince(DateTimeOffset threshold)
        {
            return query.Where(x =>
                (x.LastHitAt ?? x.CreatedAt) < threshold && (x.RequestedAt == null || x.RequestedAt < threshold)
            );
        }
    }

    extension(Entry entry)
    {
        // Counted hits reach the database later, and until then an entry about to expire as unused would still look unused.
        public bool IsHitUrgent(DateTimeOffset hitAt, TimeSpan keepUnused)
        {
            return keepUnused > TimeSpan.Zero && hitAt - (entry.LastHitAt ?? entry.CreatedAt) > keepUnused / 2;
        }
    }
}
