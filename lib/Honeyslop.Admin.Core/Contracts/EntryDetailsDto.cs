using Honeyslop.Data.Entities;
using Honeyslop.Llm.Contracts;

namespace Honeyslop.Admin.Core.Contracts;

// CanAddHoneytoken: the model wrote the response, and would be given a honeytoken if it did so again.
public sealed record EntryDetailsDto(
    Entry Entry,
    CountryDto? Country,
    bool Favorite,
    long? CurrentId,
    GenerationOutputDto? Output,
    int DefaultResponseDelayMilliseconds,
    bool NoiseEnabled,
    bool CanAddHoneytoken,
    DateTimeOffset AsOf
);
