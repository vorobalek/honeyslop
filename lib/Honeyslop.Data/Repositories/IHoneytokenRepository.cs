using Honeyslop.Data.Contracts;
using Honeyslop.Data.Entities;
using Honeyslop.Data.Enums;

namespace Honeyslop.Data.Repositories;

public interface IHoneytokenRepository
{
    Task<bool> TryAddAsync(Honeytoken honeytoken, CancellationToken cancellationToken);
    Task<Honeytoken?> GetByValueOrDefaultAsync(string value, CancellationToken cancellationToken);
    Task<Honeytoken[]> GetAllAsync(CancellationToken cancellationToken);
    Task<HoneytokenActivity[]> GetActivityAsync(IReadOnlyCollection<long> ids, CancellationToken cancellationToken);

    Task<HoneytokenActivity[]> GetPageAsync(
        string? search,
        HoneytokenOrder order,
        SortDirection direction,
        int pageNumber,
        int pageSize,
        CancellationToken cancellationToken
    );

    Task<int> CountAsync(string? search, CancellationToken cancellationToken);
    Task<long[]> SetFieldsAsync(
        IReadOnlyCollection<long> ids,
        HoneytokenFields fields,
        CancellationToken cancellationToken
    );
    Task<int> DeleteAsync(IReadOnlyCollection<long> ids, CancellationToken cancellationToken);

    // Those the requests have where they are looked for.
    Task<FoundHoneytoken[]> GetFoundAsync(IReadOnlyCollection<long> requestIds, CancellationToken cancellationToken);

    // Those the request has, and those it is still to be searched for.
    Task<Honeytoken[]> GetPossibleInRequestAsync(long requestId, CancellationToken cancellationToken);
    Task<Honeytoken[]> GetPossibleInEntryAsync(long entryId, CancellationToken cancellationToken);

    Task AddFoundAsync(IReadOnlyCollection<RequestHoneytoken> found, CancellationToken cancellationToken);

    // Finds the honeytokens the stored entries have.
    Task FindInEntriesAsync(IReadOnlyCollection<Entry> entries, CancellationToken cancellationToken);

    // Searches the next entries or requests stored before some honeytoken. False when there is nothing left to search.
    Task<bool> SearchPastAsync(int count, CancellationToken cancellationToken);
}
