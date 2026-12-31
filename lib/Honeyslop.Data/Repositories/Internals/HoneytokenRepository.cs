using System.Security.Cryptography;
using System.Text;
using Honeyslop.Data.Contracts;
using Honeyslop.Data.Entities;
using Honeyslop.Data.Enums;
using Honeyslop.Data.Extensions;
using Honeyslop.Data.Honeytokens;
using Microsoft.EntityFrameworkCore;

namespace Honeyslop.Data.Repositories.Internals;

internal sealed class HoneytokenRepository(ApplicationDbContext dbContext) : IHoneytokenRepository
{
    public async Task<bool> TryAddAsync(Honeytoken honeytoken, CancellationToken cancellationToken)
    {
        honeytoken.ValueHash = Hash(honeytoken.Value);
        await dbContext.Honeytokens.AddAsync(honeytoken, cancellationToken);
        try
        {
            await dbContext.SaveChangesAsync(cancellationToken);
            return true;
        }
        catch (DbUpdateException exception) when (exception.IsUniqueViolation)
        {
            return false;
        }
        finally
        {
            dbContext.ChangeTracker.Clear();
        }
    }

    public Task<Honeytoken?> GetByValueOrDefaultAsync(string value, CancellationToken cancellationToken)
    {
        var hash = Hash(value);
        return dbContext.Honeytokens.AsNoTracking().SingleOrDefaultAsync(x => x.ValueHash == hash, cancellationToken);
    }

    public Task<Honeytoken[]> GetAllAsync(CancellationToken cancellationToken)
    {
        return dbContext.Honeytokens.AsNoTracking().OrderBy(x => x.Id).ToArrayAsync(cancellationToken);
    }

    public Task<HoneytokenActivity[]> GetActivityAsync(
        IReadOnlyCollection<long> ids,
        CancellationToken cancellationToken
    )
    {
        return Summarize(dbContext.Honeytokens.Where(x => ids.Contains(x.Id)))
            .OrderBy(x => x.Honeytoken.Id)
            .ToArrayAsync(cancellationToken);
    }

    public Task<HoneytokenActivity[]> GetPageAsync(
        string? search,
        HoneytokenOrder order,
        SortDirection direction,
        int pageNumber,
        int pageSize,
        CancellationToken cancellationToken
    )
    {
        var query = Summarize(Matching(search));
        query = order switch
        {
            HoneytokenOrder.Value => query.SortBy(x => x.Honeytoken.Value, direction),
            HoneytokenOrder.CreatedBy => query
                .SortBy(x => x.Honeytoken.CreatedBy ?? string.Empty, direction)
                .ThenByDescending(x => x.Honeytoken.Id),
            HoneytokenOrder.Requests => query.SortBy(x => x.Requests, direction).ThenByDescending(x => x.Honeytoken.Id),
            HoneytokenOrder.LastSeenAt => query
                .SortBy(x => x.LastSeenAt ?? DateTimeOffset.MinValue, direction)
                .ThenByDescending(x => x.Honeytoken.Id),
            _ => query.SortBy(x => x.Honeytoken.Id, direction),
        };
        return query.Skip(pageNumber * pageSize).Take(pageSize).ToArrayAsync(cancellationToken);
    }

    public Task<int> CountAsync(string? search, CancellationToken cancellationToken)
    {
        return Matching(search).CountAsync(cancellationToken);
    }

    public async Task<long[]> SetFieldsAsync(
        IReadOnlyCollection<long> ids,
        HoneytokenFields fields,
        CancellationToken cancellationToken
    )
    {
        await dbContext
            .Honeytokens.Where(x => ids.Contains(x.Id))
            .ExecuteUpdateAsync(setters => setters.SetProperty(x => x.Fields, fields), cancellationToken);
        return await dbContext
            .Honeytokens.Where(x => ids.Contains(x.Id))
            .OrderBy(x => x.Id)
            .Select(x => x.Id)
            .ToArrayAsync(cancellationToken);
    }

    public Task<int> DeleteAsync(IReadOnlyCollection<long> ids, CancellationToken cancellationToken)
    {
        return dbContext.Honeytokens.Where(x => ids.Contains(x.Id)).ExecuteDeleteAsync(cancellationToken);
    }

    public Task<FoundHoneytoken[]> GetFoundAsync(
        IReadOnlyCollection<long> requestIds,
        CancellationToken cancellationToken
    )
    {
        return dbContext
            .RequestHoneytokens.Where(x => requestIds.Contains(x.RequestId))
            .Join(
                dbContext.Honeytokens,
                x => x.HoneytokenId,
                x => x.Id,
                (found, honeytoken) =>
                    new
                    {
                        found.RequestId,
                        Honeytoken = honeytoken,
                        Found = found.Found & honeytoken.Fields,
                    }
            )
            .Where(x => x.Found != 0)
            .OrderBy(x => x.RequestId)
            .ThenBy(x => x.Honeytoken.Id)
            .Select(x => new FoundHoneytoken
            {
                RequestId = x.RequestId,
                HoneytokenId = x.Honeytoken.Id,
                Value = x.Honeytoken.Value,
                Found = x.Found,
            })
            .ToArrayAsync(cancellationToken);
    }

    public Task<Honeytoken[]> GetPossibleInRequestAsync(long requestId, CancellationToken cancellationToken)
    {
        return dbContext
            .Honeytokens.AsNoTracking()
            .Where(x =>
                x.SearchBelowId > requestId
                || dbContext.RequestHoneytokens.Any(y => y.RequestId == requestId && y.HoneytokenId == x.Id)
            )
            .OrderBy(x => x.Id)
            .ToArrayAsync(cancellationToken);
    }

    public Task<Honeytoken[]> GetPossibleInEntryAsync(long entryId, CancellationToken cancellationToken)
    {
        return dbContext
            .Honeytokens.AsNoTracking()
            .Where(x =>
                x.SearchEntriesBelowId > entryId
                || dbContext.EntryHoneytokens.Any(y => y.EntryId == entryId && y.HoneytokenId == x.Id)
            )
            .OrderBy(x => x.Id)
            .ToArrayAsync(cancellationToken);
    }

    public async Task AddFoundAsync(IReadOnlyCollection<RequestHoneytoken> found, CancellationToken cancellationToken)
    {
        if (found.Count == 0)
            return;
        var requestIds = found.Select(x => x.RequestId).ToArray();
        var honeytokenIds = found.Select(x => x.HoneytokenId).ToArray();
        var fields = found.Select(x => (int)x.Found).ToArray();
        // The honeytoken or the request may be deleted by now, and the search of the past may have been here first.
        await dbContext.Database.ExecuteSqlAsync(
            $"""
            insert into public.request_honeytoken (request_id, honeytoken_id, found)
            select found.request_id, found.honeytoken_id, found.fields
            from unnest({requestIds}, {honeytokenIds}, {fields}) as found (request_id, honeytoken_id, fields)
            join public.request on request.id = found.request_id
            join public.honeytoken on honeytoken.id = found.honeytoken_id
            order by found.request_id, found.honeytoken_id
            on conflict (request_id, honeytoken_id) do nothing
            """,
            cancellationToken
        );
    }

    // The honeytokens are read once the entries are stored: one created in the meantime either is read here, or its search of the past sees the entries.
    public async Task FindInEntriesAsync(IReadOnlyCollection<Entry> entries, CancellationToken cancellationToken)
    {
        await AddFoundAsync(entries, await GetAllAsync(cancellationToken), cancellationToken);
    }

    public async Task<bool> SearchPastAsync(int count, CancellationToken cancellationToken)
    {
        var honeytoken = await dbContext
            .Honeytokens.AsNoTracking()
            .Where(x => x.SearchBelowId != null || x.SearchEntriesBelowId != null)
            .OrderBy(x => x.Id)
            .FirstOrDefaultAsync(cancellationToken);
        if (honeytoken is null)
            return false;
        if (honeytoken.SearchEntriesBelowId is { } entriesBelow)
            await SearchEntriesAsync(honeytoken, entriesBelow, count, cancellationToken);
        else if (honeytoken.SearchBelowId is { } requestsBelow)
            await SearchRequestsAsync(honeytoken, requestsBelow, count, cancellationToken);
        return true;
    }

    private async Task SearchEntriesAsync(
        Honeytoken honeytoken,
        long below,
        int count,
        CancellationToken cancellationToken
    )
    {
        var entries = await dbContext
            .Entries.AsNoTracking()
            .Where(x => x.Id < below)
            .OrderByDescending(x => x.Id)
            .Take(count)
            .ToArrayAsync(cancellationToken);
        await AddFoundAsync(entries, [honeytoken], cancellationToken);

        long? next = entries.Length < count ? null : entries[^1].Id;
        // Another worker may have searched the same entries at the same time: the one that is late moves nothing.
        await dbContext
            .Honeytokens.Where(x => x.Id == honeytoken.Id && x.SearchEntriesBelowId == below)
            .ExecuteUpdateAsync(setters => setters.SetProperty(x => x.SearchEntriesBelowId, next), cancellationToken);
    }

    private async Task SearchRequestsAsync(
        Honeytoken honeytoken,
        long below,
        int count,
        CancellationToken cancellationToken
    )
    {
        var logged = await dbContext
            .Requests.AsNoTracking()
            .Where(x => x.Id < below)
            .OrderByDescending(x => x.Id)
            .Take(count)
            .Select(x => new RequestRecord
            {
                Id = x.Id,
                Host = x.Host,
                Target = x.Target,
                Headers = x.Headers,
                Cookies = x.Cookies,
                Body = x.Body,
            })
            .ToArrayAsync(cancellationToken);
        await AddFoundAsync(
            [
                .. logged
                    .Select(x => new RequestHoneytoken
                    {
                        RequestId = x.Id,
                        HoneytokenId = honeytoken.Id,
                        Found = RequestText.Of(x).Find(honeytoken.Value),
                    })
                    .Where(x => x.Found != HoneytokenFields.None),
            ],
            cancellationToken
        );

        long? next = logged.Length < count ? null : logged[^1].Id;
        // As with the entries.
        await dbContext
            .Honeytokens.Where(x => x.Id == honeytoken.Id && x.SearchBelowId == below)
            .ExecuteUpdateAsync(setters => setters.SetProperty(x => x.SearchBelowId, next), cancellationToken);
    }

    private async Task AddFoundAsync(
        IReadOnlyCollection<Entry> entries,
        Honeytoken[] honeytokens,
        CancellationToken cancellationToken
    )
    {
        if (honeytokens.Length == 0)
            return;
        var found = entries
            .Select(x => (x.Id, Text: new EntryText(x)))
            .SelectMany(x =>
                honeytokens.Where(y => x.Text.Has(y.Value)).Select(y => (EntryId: x.Id, HoneytokenId: y.Id))
            )
            .ToArray();
        if (found.Length == 0)
            return;
        var entryIds = found.Select(x => x.EntryId).ToArray();
        var honeytokenIds = found.Select(x => x.HoneytokenId).ToArray();
        // The honeytoken or the entry may be deleted by now, and an entry is searched again once it has a response.
        await dbContext.Database.ExecuteSqlAsync(
            $"""
            insert into public.entry_honeytoken (entry_id, honeytoken_id)
            select found.entry_id, found.honeytoken_id
            from unnest({entryIds}, {honeytokenIds}) as found (entry_id, honeytoken_id)
            join public.entry on entry.id = found.entry_id
            join public.honeytoken on honeytoken.id = found.honeytoken_id
            order by found.entry_id, found.honeytoken_id
            on conflict (entry_id, honeytoken_id) do nothing
            """,
            cancellationToken
        );
    }

    private IQueryable<HoneytokenActivity> Summarize(IQueryable<Honeytoken> honeytokens)
    {
        return honeytokens
            .AsNoTracking()
            .Select(x => new HoneytokenActivity
            {
                Honeytoken = x,
                Requests = dbContext.RequestHoneytokens.Count(y => y.HoneytokenId == x.Id && (y.Found & x.Fields) != 0),
                LastSeenAt = dbContext
                    .RequestHoneytokens.Where(y => y.HoneytokenId == x.Id && (y.Found & x.Fields) != 0)
                    .Join(dbContext.Requests, y => y.RequestId, y => y.Id, (_, y) => (DateTimeOffset?)y.ReceivedAt)
                    .Max(),
            });
    }

    private IQueryable<Honeytoken> Matching(string? search)
    {
        var query = dbContext.Honeytokens.AsNoTracking();
        if (string.IsNullOrWhiteSpace(search))
            return query;
        var pattern = search.Trim().ContainsPattern;
        return query.Where(x => EF.Functions.ILike(x.Value, pattern, LikePatterns.Escape));
    }

    private static byte[] Hash(string value)
    {
        return SHA256.HashData(Encoding.UTF8.GetBytes(value));
    }
}
