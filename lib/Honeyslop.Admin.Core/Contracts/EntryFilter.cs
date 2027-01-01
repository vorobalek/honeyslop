using Honeyslop.Common;
using Honeyslop.Data.Enums;

namespace Honeyslop.Admin.Core.Contracts;

public sealed record EntryFilter(
    string? Host = null,
    string? Target = null,
    AnyOf<EntryState>? State = null,
    AnyOf<EntryOrigin>? Origin = null,
    long? HoneytokenId = null
)
{
    public bool IsEmpty =>
        string.IsNullOrWhiteSpace(Host)
        && string.IsNullOrWhiteSpace(Target)
        && State is not { Count: > 0 }
        && Origin is not { Count: > 0 }
        && HoneytokenId is null;
}
