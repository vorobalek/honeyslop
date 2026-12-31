using Honeyslop.Admin.Core.Contracts;
using Honeyslop.Llm.Contracts;

namespace Honeyslop.Admin.Core.Services;

public interface IEntriesService
{
    const int PageSize = 50;

    Task<EntriesPageDto> GetPageAsync(EntriesQuery query, CancellationToken cancellationToken);
    Task<EntryDetailsDto?> GetAsync(long id, CancellationToken cancellationToken);
    Task<GenerationOutputDto?> GetOutputAsync(long id, CancellationToken cancellationToken);
    Task<string?> GetPreviewAsync(long id, CancellationToken cancellationToken);
    Task<int> ExpireAsync(IReadOnlyCollection<long> ids, CancellationToken cancellationToken);
    Task<int> ExpireMatchingAsync(EntryFilter filter, CancellationToken cancellationToken);
    Task<EntryChangeDto> RegenerateAsync(
        IReadOnlyCollection<long> ids,
        string? guidance,
        ServingChange serving,
        CancellationToken cancellationToken
    );
    Task<EntryChangeDto> ReplaceAsync(
        IReadOnlyCollection<long> ids,
        EntryResponseDto response,
        ServingChange serving,
        CancellationToken cancellationToken
    );
    Task<EntryChangeDto> CreateAsync(
        EntryRequestDto request,
        string? guidance,
        ServingChange serving,
        CancellationToken cancellationToken
    );
    Task<EntryChangeDto> CreateWithResponseAsync(
        EntryAddressDto address,
        EntryResponseDto response,
        ServingChange serving,
        CancellationToken cancellationToken
    );
    Task<EntryChangeDto> CreateForStaticAsync(
        string? guidance,
        ServingChange serving,
        CancellationToken cancellationToken
    );
    Task<EntryChangeDto> CreateForStaticWithResponseAsync(
        EntryResponseDto response,
        ServingChange serving,
        CancellationToken cancellationToken
    );
    Task<EntryChangeDto> SetServingAsync(
        IReadOnlyCollection<long> ids,
        ServingChange serving,
        CancellationToken cancellationToken
    );
}
