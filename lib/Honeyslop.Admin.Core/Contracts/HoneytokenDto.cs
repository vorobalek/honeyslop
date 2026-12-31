using Honeyslop.Data.Enums;

namespace Honeyslop.Admin.Core.Contracts;

// Searching: the requests logged before it are still being looked through.
public sealed record HoneytokenDto(
    long Id,
    string Value,
    HoneytokenFields[] Fields,
    string? CreatedBy,
    DateTimeOffset CreatedAt,
    bool Searching,
    int Requests,
    DateTimeOffset? LastSeenAt
);
