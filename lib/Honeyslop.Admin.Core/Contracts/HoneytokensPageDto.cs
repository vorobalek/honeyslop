namespace Honeyslop.Admin.Core.Contracts;

public sealed record HoneytokensPageDto(PagedDto<HoneytokenDto> Honeytokens,
    DateTimeOffset AsOf);
