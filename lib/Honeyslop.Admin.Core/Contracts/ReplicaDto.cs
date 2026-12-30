namespace Honeyslop.Admin.Core.Contracts;

public sealed record ReplicaDto(string Name,
    string? Commit,
    DateTimeOffset? StartedAt);