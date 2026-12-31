using Honeyslop.Admin.Core.Contracts;
using Honeyslop.Admin.Core.Services;

namespace Honeyslop.Admin.Mcp.Records;

public sealed class ContactRecords(IBlockedContactsService blockedContactsService, IReportsService reportsService)
    : IRecords
{
    internal const string Readable = """
        contacts: blocked and bounced abuse addresses and @domains. filter search. Bounce status 5.x.x is permanent, 4.x.x a delay
        """;

    internal const string Writable = "contacts: filter ids, the addresses. blocked true|false, note";

    public RecordKind Kind => RecordKind.Contacts;
    public string ReadReference => Readable;
    public string WriteReference => Writable;

    public async Task<object> GetAsync(RecordQuery query, CancellationToken cancellationToken)
    {
        query.EnsureOnly(filter: query.Id is null, page: true);
        var search = query.Id ?? RecordJson.Read<Filters>(query.Filter, "filter").Search;
        var blocked = await blockedContactsService.GetPageAsync(
            new BlockedContactsQuery(search, query.Page, query.Limit),
            cancellationToken
        );
        var bounced = await reportsService.GetBouncedContactsAsync(
            new BouncedContactsQuery(0, search, query.Page, query.Limit),
            cancellationToken
        );
        return new
        {
            Blocked = RecordTable.From(blocked.Contacts, Row),
            Bounced = RecordTable.From(bounced.Contacts, Row),
        };
    }

    public async Task<object> GetAsync(string[] ids, CancellationToken cancellationToken)
    {
        var blocked = new List<IReadOnlyDictionary<string, object?>>();
        var bounced = new List<IReadOnlyDictionary<string, object?>>();
        var unknown = new List<string>();
        foreach (var id in ids)
        {
            var known = blocked.Count + bounced.Count;
            blocked.AddRange(
                (
                    await FindAsync(
                        id,
                        x => x.Contact,
                        async page =>
                            (
                                await blockedContactsService.GetPageAsync(
                                    new BlockedContactsQuery(id, page, RecordQuery.MaxLimit),
                                    cancellationToken
                                )
                            ).Contacts
                    )
                ).Select(Row)
            );
            bounced.AddRange(
                (
                    await FindAsync(
                        id,
                        x => x.Contact,
                        async page =>
                            (
                                await reportsService.GetBouncedContactsAsync(
                                    new BouncedContactsQuery(0, id, page, RecordQuery.MaxLimit),
                                    cancellationToken
                                )
                            ).Contacts
                    )
                ).Select(Row)
            );
            if (blocked.Count + bounced.Count == known)
                unknown.Add(id);
        }

        return new
        {
            Blocked = RecordTable.From([.. blocked], blocked.Count),
            Bounced = RecordTable.From([.. bounced], bounced.Count),
            Unknown = unknown.Count > 0 ? unknown : null,
        };
    }

    public async Task<object> SetAsync(RecordChange change, CancellationToken cancellationToken)
    {
        var values = RecordJson.Read<Values>(change.Values, "values");
        if (change.Ids.Length == 0 || change.Filter is not null || values.Blocked is not { } blocked)
            throw new MalformedCallException(
                "Give the addresses or @domains as filter ids, and blocked true or false."
            );
        if (blocked)
        {
            var added = await blockedContactsService.BlockAsync(change.Ids, values.Note, cancellationToken);
            RecordJson.EnsureDone(added.Errors);
            return new { Blocked = added.Changed };
        }

        var removed = await blockedContactsService.UnblockAsync(change.Ids, cancellationToken);
        RecordJson.EnsureDone(removed.Errors);
        return new { Unblocked = removed.Changed };
    }

    // The search matches any part, so a domain finds all its addresses and may itself be on a later page.
    private static async Task<T[]> FindAsync<T>(string id, Func<T, string> contact, Func<int, Task<PagedDto<T>>> load)
    {
        for (var page = 0; ; page++)
        {
            var loaded = await load(page);
            T[] found = [.. loaded.Items.Where(x => contact(x).Equals(id, StringComparison.OrdinalIgnoreCase))];
            if (found.Length > 0 || page + 1 >= loaded.PageCount)
                return found;
        }
    }

    private static Dictionary<string, object?> Row(BlockedContactDto x)
    {
        return new Dictionary<string, object?>
        {
            ["contact"] = x.Contact,
            ["note"] = x.Note,
            ["by"] = x.CreatedBy,
            ["time"] = RecordTable.Time(x.CreatedAt),
        };
    }

    private static Dictionary<string, object?> Row(BouncedContactDto x)
    {
        return new Dictionary<string, object?>
        {
            ["contact"] = x.Contact,
            ["blocked"] = x.Blocked,
            ["bounces"] = x.Bounces,
            ["reports"] = x.Reports,
            ["lastReport"] = x.LastReportId,
            ["lastTime"] = RecordTable.Time(x.LastBouncedAt),
            ["lastStatus"] = x.LastStatus,
            ["lastDiagnostic"] = x.LastDiagnostic,
        };
    }

    internal sealed record Filters
    {
        public string? Search { get; init; }
    }

    internal sealed record Values
    {
        public bool? Blocked { get; init; }
        public string? Note { get; init; }
    }
}
