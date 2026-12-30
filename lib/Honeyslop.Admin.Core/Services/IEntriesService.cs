using Honeyslop.Admin.Core.Contracts;
using Honeyslop.Data.Enums;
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
    Task<EntryChangeDto> RegenerateAsync(IReadOnlyCollection<long> ids, string? guidance, CancellationToken cancellationToken);
    Task<EntryChangeDto> ReplaceAsync(IReadOnlyCollection<long> ids, EntryResponseDto response, CancellationToken cancellationToken);
    Task<EntryChangeDto> CreateAsync(EntryRequestDto request, string? guidance, CancellationToken cancellationToken);
    Task<EntryChangeDto> CreateWithResponseAsync(EntryAddressDto address, EntryResponseDto response, CancellationToken cancellationToken);
    Task<EntryChangeDto> CreateForStaticAsync(string? guidance, CancellationToken cancellationToken);
    Task<EntryChangeDto> CreateForStaticWithResponseAsync(EntryResponseDto response, CancellationToken cancellationToken);
    Task<EntryChangeDto> SetResponseDelayAsync(IReadOnlyCollection<long> ids, int? milliseconds, CancellationToken cancellationToken);
    Task<EntryChangeDto> SetNoiseAsync(IReadOnlyCollection<long> ids, NoiseTier? tier, CancellationToken cancellationToken);
}