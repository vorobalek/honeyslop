using Honeyslop.Data.Entities;
using Honeyslop.Data.Enums;

namespace Honeyslop.Data.Repositories;

public interface IComponentInstanceRepository
{
    Task<ComponentInstance[]> GetAllAsync(CancellationToken cancellationToken);
    Task ReportAsync(
        ComponentKind component,
        string name,
        string? commit,
        DateTimeOffset startedAt,
        CancellationToken cancellationToken
    );
    Task<int> DeleteAsync(ComponentKind component, string name, CancellationToken cancellationToken);
    Task<int> DeleteOthersAsync(ComponentKind component, string name, CancellationToken cancellationToken);
    Task<int> DeleteUnseenSinceAsync(DateTimeOffset threshold, CancellationToken cancellationToken);
}
