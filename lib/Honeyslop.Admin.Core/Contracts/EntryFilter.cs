using Honeyslop.Data.Enums;

namespace Honeyslop.Admin.Core.Contracts;

public sealed record EntryFilter(
    string? Host = null,
    string? Target = null,
    EntryState? State = null,
    EntryOrigin? Origin = null,
    long? HoneytokenId = null
)
{
    public bool IsEmpty =>
        string.IsNullOrWhiteSpace(Host)
        && string.IsNullOrWhiteSpace(Target)
        && State is null
        && Origin is null
        && HoneytokenId is null;
}
