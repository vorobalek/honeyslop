namespace Honeyslop.Admin.Core.Contracts;

public sealed record ReportDetailsDto(
    ReportDto Report,
    CountryDto? Country,
    bool Favorite,
    string Body,
    string? MessageId,
    string? From,
    bool FromIsExpected,
    ReportBounceDto[] Bounces
);
