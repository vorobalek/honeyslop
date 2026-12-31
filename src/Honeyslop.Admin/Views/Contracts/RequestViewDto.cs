using Honeyslop.Admin.Core.Contracts;
using Honeyslop.Data.Entities;
using Honeyslop.Data.Responses;

namespace Honeyslop.Admin.Views.Contracts;

// Found: the honeytokens the request has. Honeytokens: those the notes point out.
public sealed record RequestViewDto(
    RequestRecord Request,
    CountryDto? Country,
    bool Favorite,
    SentResponse? Response,
    RequestHeaderDto[] Headers,
    RequestNotesDto Notes,
    HoneytokenMatchDto[] Found,
    HoneytokenDto[] Honeytokens
);
