using Honeyslop.Data.Enums;

namespace Honeyslop.Admin.Core.Contracts;

public sealed record ComponentDto(ComponentKind Kind,
    ReplicaDto[] Replicas);