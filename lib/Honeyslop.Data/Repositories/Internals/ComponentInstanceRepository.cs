using Honeyslop.Data.Entities;
using Honeyslop.Data.Enums;
using Microsoft.EntityFrameworkCore;

namespace Honeyslop.Data.Repositories.Internals;

internal sealed class ComponentInstanceRepository(ApplicationDbContext dbContext) : IComponentInstanceRepository
{
    public Task<ComponentInstance[]> GetAllAsync(CancellationToken cancellationToken)
    {
        return dbContext
            .ComponentInstances
            .AsNoTracking()
            .OrderBy(x => x.Component)
            .ThenBy(x => x.Name)
            .ToArrayAsync(cancellationToken);
    }

    public Task ReportAsync(ComponentKind component, string name, string? commit, DateTimeOffset startedAt, CancellationToken cancellationToken)
    {
        return dbContext
            .Database
            .ExecuteSqlAsync(
                $"""
                 insert into public.component_instance (component, name, commit, started_at, seen_at)
                 values ({(int)component}, {name}, {commit}, {startedAt}, now())
                 on conflict (component, name) do update
                     set commit = excluded.commit, started_at = excluded.started_at, seen_at = excluded.seen_at
                 """,
                cancellationToken);
    }

    public Task<int> DeleteAsync(ComponentKind component, string name, CancellationToken cancellationToken)
    {
        return dbContext
            .ComponentInstances
            .Where(x => x.Component == component && x.Name == name)
            .ExecuteDeleteAsync(cancellationToken);
    }

    public Task<int> DeleteOthersAsync(ComponentKind component, string name, CancellationToken cancellationToken)
    {
        return dbContext
            .ComponentInstances
            .Where(x => x.Component == component && x.Name != name)
            .ExecuteDeleteAsync(cancellationToken);
    }

    public Task<int> DeleteUnseenSinceAsync(DateTimeOffset threshold, CancellationToken cancellationToken)
    {
        return dbContext
            .ComponentInstances
            .Where(x => x.Component != ComponentKind.Migrator && x.SeenAt < threshold)
            .ExecuteDeleteAsync(cancellationToken);
    }
}