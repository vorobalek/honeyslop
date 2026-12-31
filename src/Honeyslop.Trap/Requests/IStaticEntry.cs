using Honeyslop.Data.Requests;

namespace Honeyslop.Trap.Requests;

public interface IStaticEntry
{
    ValueTask<EntryKey?> FindKeyAsync(long entryId, CancellationToken cancellationToken);
}
