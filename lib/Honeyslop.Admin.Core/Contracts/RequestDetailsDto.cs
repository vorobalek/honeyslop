using Honeyslop.Data.Entities;
using Honeyslop.Data.Responses;

namespace Honeyslop.Admin.Core.Contracts;

// Cookies: null for those who may not see them.
public sealed record RequestDetailsDto(
    RequestRecord Request,
    CountryDto? Country,
    bool Favorite,
    SentResponse? Response,
    string? Cookies
);
