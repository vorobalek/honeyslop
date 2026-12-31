using System.Linq.Expressions;
using Honeyslop.Common;
using Honeyslop.Data.Entities;
using Microsoft.EntityFrameworkCore;
using Npgsql;

namespace Honeyslop.Data.Repositories.Internals;

internal sealed class DelayLearningJobRepository(ApplicationDbContext dbContext) : IDelayLearningJobRepository
{
    private const int ClaimCandidates = 8;

    public async Task EnqueueAsync(
        IReadOnlyCollection<string> clientIps,
        DateTimeOffset now,
        CancellationToken cancellationToken
    )
    {
        if (clientIps.Count == 0)
            return;

        // Several traps queue one client at the same moment. The same order everywhere keeps them from waiting for each other in a circle.
        string[] ordered = [.. clientIps.Order(StringComparer.Ordinal)];
        await dbContext.Database.ExecuteSqlAsync(
            $"""
            insert into public.delay_learning_job (client_ip, in_work, created_at)
            select client_ip, false, {now}
            from unnest({ordered}) with ordinality as client (client_ip, position)
            order by position
            on conflict (client_ip, in_work) do nothing
            """,
            cancellationToken
        );
    }

    public async Task<DelayLearningJob?> TryClaimNextAsync(
        string claimedBy,
        DateTimeOffset now,
        DateTimeOffset staleBefore,
        CancellationToken cancellationToken
    )
    {
        var worker = claimedBy.Truncate(Entry.ClaimedByMaxLength);
        Expression<Func<DelayLearningJob, bool>> claimable = x =>
            x.InWork && x.ClaimedAt < staleBefore
            || !x.InWork && !dbContext.DelayLearningJobs.Any(y => y.ClientIp == x.ClientIp && y.InWork);
        var candidates = await dbContext
            .DelayLearningJobs.Where(claimable)
            .OrderBy(x => x.Id)
            .Select(x => x.Id)
            .Take(ClaimCandidates)
            .ToArrayAsync(cancellationToken);

        foreach (var id in candidates)
        {
            int claimed;
            try
            {
                claimed = await dbContext
                    .DelayLearningJobs.Where(x => x.Id == id)
                    .Where(claimable)
                    .ExecuteUpdateAsync(
                        setters =>
                            setters
                                .SetProperty(x => x.InWork, true)
                                .SetProperty(x => x.ClaimedBy, worker)
                                .SetProperty(x => x.ClaimedAt, now),
                        cancellationToken
                    );
            }
            catch (PostgresException exception) when (exception.SqlState == PostgresErrorCodes.UniqueViolation)
            {
                continue;
            }

            if (claimed > 0)
                return await dbContext
                    .DelayLearningJobs.AsNoTracking()
                    .SingleOrDefaultAsync(x => x.Id == id && x.ClaimedBy == worker, cancellationToken);
        }

        return null;
    }

    public async Task<bool> CompleteAsync(long id, string claimedBy, CancellationToken cancellationToken)
    {
        var worker = claimedBy.Truncate(Entry.ClaimedByMaxLength);
        return await dbContext
                .DelayLearningJobs.Where(x => x.Id == id && x.ClaimedBy == worker)
                .ExecuteDeleteAsync(cancellationToken) > 0;
    }

    public Task<int> CountWaitingAsync(CancellationToken cancellationToken)
    {
        return dbContext.DelayLearningJobs.CountAsync(x => !x.InWork, cancellationToken);
    }

    public Task<int> ClearAsync(CancellationToken cancellationToken)
    {
        return dbContext.DelayLearningJobs.ExecuteDeleteAsync(cancellationToken);
    }
}
