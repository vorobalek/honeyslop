using Honeyslop.Admin.Core.Contracts;
using Honeyslop.Admin.Core.Services;

namespace Honeyslop.Admin.Mcp.Records;

public sealed class ContactRecords(IBlockedContactsService blockedContactsService, IReportsService reportsService) : IRecords
{
    internal const string About =
        """
        contacts: blocked and bounced abuse addresses and @domains. filter search. Bounce status 5.x.x is permanent, 4.x.x a delay
         set: blocked true|false, note
        """;

    public RecordKind Kind => RecordKind.Contacts;
    public string Reference => About;

    public async Task<object> GetAsync(RecordQuery query, CancellationToken cancellationToken)
    {
        var search = query.Id ?? RecordJson.Read<Filters>(query.Filter, "filter").Search;
        var blocked = await blockedContactsService.GetPageAsync(new BlockedContactsQuery(search, query.Page, query.Limit), cancellationToken);
        var bounced = await reportsService.GetBouncedContactsAsync(new BouncedContactsQuery(0, search, query.Page, query.Limit), cancellationToken);
        return new
        {
            Blocked = RecordTable.From(blocked.Contacts, x => new Dictionary<string, object?>
            {
                ["contact"] = x.Contact,
                ["note"] = x.Note,
                ["by"] = x.CreatedBy,
                ["time"] = RecordTable.Time(x.CreatedAt)
            }),
            Bounced = RecordTable.From(bounced.Contacts, x => new Dictionary<string, object?>
            {
                ["contact"] = x.Contact,
                ["blocked"] = x.Blocked,
                ["bounces"] = x.Bounces,
                ["reports"] = x.Reports,
                ["lastReport"] = x.LastReportId,
                ["lastTime"] = RecordTable.Time(x.LastBouncedAt),
                ["lastStatus"] = x.LastStatus,
                ["lastDiagnostic"] = x.LastDiagnostic
            })
        };
    }

    public async Task<object> SetAsync(RecordChange change, CancellationToken cancellationToken)
    {
        var values = RecordJson.Read<Values>(change.Values, "values");
        if (change.Ids.Length == 0 || change.Filter is not null || values.Blocked is not { } blocked)
            throw new MalformedCallException("Give the addresses or @domains as ids, and blocked true or false.");
        if (blocked)
        {
            var added = await blockedContactsService.BlockAsync(change.Ids, values.Note, cancellationToken);
            RecordJson.EnsureDone(added.Errors);
            return new
            {
                Blocked = added.Changed
            };
        }

        var removed = await blockedContactsService.UnblockAsync(change.Ids, cancellationToken);
        RecordJson.EnsureDone(removed.Errors);
        return new
        {
            Unblocked = removed.Changed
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
