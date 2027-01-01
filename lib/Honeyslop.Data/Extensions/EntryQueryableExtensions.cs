using Honeyslop.Data.Entities;
using Honeyslop.Data.Enums;
using Honeyslop.Data.Requests;
using Microsoft.EntityFrameworkCore;

namespace Honeyslop.Data.Extensions;

internal static class EntryQueryableExtensions
{
    extension(IQueryable<Entry> query)
    {
        public IQueryable<Entry> FilterBy(
            string? host,
            string? target,
            IReadOnlyCollection<EntryState>? states,
            IReadOnlyCollection<EntryOrigin>? origins
        )
        {
            if (!string.IsNullOrWhiteSpace(host))
            {
                var pattern = host.Trim().ContainsPattern;
                query = query.Where(x => EF.Functions.ILike(x.Host!, pattern, LikePatterns.Escape));
            }

            if (!string.IsNullOrWhiteSpace(target))
            {
                var pattern = target.Trim().ContainsPattern;
                query = query.Where(x => EF.Functions.ILike(x.Target!, pattern, LikePatterns.Escape));
            }

            if (states is { Count: > 0 })
            {
                var statuses = states.Select(x => x.Status).Distinct().ToArray();
                query = query.Where(x => statuses.Contains(x.Status));
                // Both are pending, and only the claim tells them apart.
                var (queued, generating) = (states.Contains(EntryState.Queued), states.Contains(EntryState.Generating));
                if (queued && !generating)
                    query = query.Where(x => x.Status != EntryStatus.Pending || x.ClaimedBy == null);
                if (generating && !queued)
                    query = query.Where(x => x.Status != EntryStatus.Pending || x.ClaimedBy != null);
            }
            else
            {
                query = query.Where(x => x.Status != EntryStatus.Expired);
            }

            if (origins is { Count: > 0 })
            {
                var wanted = origins.ToArray();
                query = query.Where(x => wanted.Contains(x.Origin));
            }

            return query;
        }

        public Task<int> ExpireAsync(DateTimeOffset now, CancellationToken cancellationToken)
        {
            return query
                .Where(x => x.Status != EntryStatus.Expired)
                .ExecuteUpdateAsync(
                    setters =>
                        setters.SetProperty(x => x.Status, EntryStatus.Expired).SetProperty(x => x.UpdatedAt, now),
                    cancellationToken
                );
        }
    }

    extension(EntryState state)
    {
        private EntryStatus Status =>
            state switch
            {
                EntryState.Queued or EntryState.Generating => EntryStatus.Pending,
                EntryState.Ready => EntryStatus.Ready,
                EntryState.Expired => EntryStatus.Expired,
                _ => EntryStatus.Failed,
            };
    }

    extension(IQueryable<RequestRecord> query)
    {
        public IQueryable<RequestRecord> FilterBy(
            string? clientIp,
            string? host,
            string? target,
            IReadOnlyCollection<RequestOutcome>? outcomes,
            long? entryId,
            long? afterId,
            string? method,
            string? userAgent,
            DateTimeOffset? since,
            DateTimeOffset? until
        )
        {
            if (!string.IsNullOrWhiteSpace(clientIp))
            {
                var exactIp = ClientAddress.ParseOrDefault(clientIp) ?? clientIp.Trim();
                query = query.Where(x => x.ClientIp == exactIp);
            }

            if (!string.IsNullOrWhiteSpace(host))
            {
                var pattern = host.Trim().ContainsPattern;
                query = query.Where(x => EF.Functions.ILike(x.Host!, pattern, LikePatterns.Escape));
            }

            if (!string.IsNullOrWhiteSpace(target))
            {
                var pattern = target.Trim().ContainsPattern;
                query = query.Where(x => EF.Functions.ILike(x.Target!, pattern, LikePatterns.Escape));
            }

            if (outcomes is { Count: > 0 })
            {
                var wanted = outcomes.ToArray();
                query = query.Where(x => wanted.Contains(x.Outcome));
            }

            if (entryId is not null)
                query = query.Where(x => x.EntryId == entryId);

            if (afterId is not null)
                query = query.Where(x => x.Id > afterId);

            if (!string.IsNullOrWhiteSpace(method))
            {
                // Several are separated by commas. The log keeps the method as it was sent.
                var methods = method
                    .ToUpperInvariant()
                    .Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);
                query = query.Where(x => methods.Contains(x.Method.ToUpper()));
            }

            if (!string.IsNullOrWhiteSpace(userAgent))
            {
                var pattern = userAgent.Trim().ContainsPattern;
                query = query.Where(x =>
                    x.UserAgent != null && EF.Functions.ILike(x.UserAgent, pattern, LikePatterns.Escape)
                );
            }

            if (since is not null)
                query = query.Where(x => x.ReceivedAt >= since);

            if (until is not null)
                query = query.Where(x => x.ReceivedAt < until);

            return query;
        }
    }
}
