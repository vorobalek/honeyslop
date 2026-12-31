using Honeyslop.Data.Entities;

namespace Honeyslop.Data.Contracts;

public sealed class HoneytokenActivity
{
    public required Honeytoken Honeytoken { get; init; }
    public required int Requests { get; init; }
    public required DateTimeOffset? LastSeenAt { get; init; }
}
