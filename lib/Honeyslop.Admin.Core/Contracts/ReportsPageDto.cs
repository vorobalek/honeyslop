namespace Honeyslop.Admin.Core.Contracts;

public sealed record ReportsPageDto(
    PagedDto<ReportDto> Reports,
    IReadOnlyDictionary<string, CountryDto> Countries,
    string[] Favorites,
    DateTimeOffset AsOf
);
