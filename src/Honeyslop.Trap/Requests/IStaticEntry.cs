using Honeyslop.Data.Requests;

namespace Honeyslop.Trap.Requests;

public interface IStaticEntry
{
    ValueTask<EntryKey?> FindRequestAsync(long entryId, CancellationToken cancellationToken);
}