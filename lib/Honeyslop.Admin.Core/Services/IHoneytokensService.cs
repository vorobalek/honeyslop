using Honeyslop.Admin.Core.Contracts;
using Honeyslop.Data.Enums;

namespace Honeyslop.Admin.Core.Services;

public interface IHoneytokensService
{
    const int PageSize = 50;

    Task<HoneytokensPageDto> GetPageAsync(HoneytokensQuery query, CancellationToken cancellationToken);
    Task<HoneytokenDto?> GetAsync(long id, CancellationToken cancellationToken);

    // Those the request has where they are looked for.
    Task<HoneytokenMatchDto[]> GetFoundAsync(long requestId, CancellationToken cancellationToken);

    // To point out honeytokens in a request, in an entry or in a request and the entry it was answered with.
    Task<INotedTexts> NoteTextsAsync(long? requestId, long? entryId, CancellationToken cancellationToken);
    Task<HoneytokenChangeDto> CreateAsync(
        string? value,
        HoneytokenFields[]? fields,
        CancellationToken cancellationToken
    );
    Task<HoneytokenChangeDto> SetFieldsAsync(
        IReadOnlyCollection<long> ids,
        HoneytokenFields[] fields,
        CancellationToken cancellationToken
    );
    Task<int> DeleteAsync(IReadOnlyCollection<long> ids, CancellationToken cancellationToken);
}
