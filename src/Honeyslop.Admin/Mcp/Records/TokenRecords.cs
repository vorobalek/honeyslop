using Honeyslop.Admin.Core.Contracts;
using Honeyslop.Admin.Core.Enums;
using Honeyslop.Admin.Core.Services;
using Honeyslop.Data.Enums;
using ModelContextProtocol;

namespace Honeyslop.Admin.Mcp.Records;

public sealed class TokenRecords(IHoneytokensService honeytokensService) : IRecords
{
    internal const string Readable =
        "tokens: honeytokens, strings looked for in every request, also percent-encoded, escaped in JSON, in Base64 and in a JWT. filter search. Who sent one: requests with filter token, its id";

    internal const string Writable = """
        tokens: filter ids. in [Host, Path, Query, Headers, Cookies, Body], where to look for it | deleted true
         without a filter creates one: value, and in unless it is everywhere. Requests already logged are searched too
        """;

    private static readonly Dictionary<string, HoneytokenColumn> Columns = new(StringComparer.OrdinalIgnoreCase)
    {
        ["id"] = HoneytokenColumn.Created,
        ["value"] = HoneytokenColumn.Value,
        ["requests"] = HoneytokenColumn.Requests,
        ["lastSeen"] = HoneytokenColumn.LastSeen,
        ["by"] = HoneytokenColumn.By,
    };

    public RecordKind Kind => RecordKind.Tokens;
    public string ReadReference => Readable;
    public string WriteReference => Writable;

    public async Task<object> GetAsync(RecordQuery query, CancellationToken cancellationToken)
    {
        query.EnsureOnly(query.Id is null, sort: query.Id is null, page: query.Id is null);
        if (query.Id is not null)
            return Row(
                await honeytokensService.GetAsync(RecordJson.ReadId(query.Id), cancellationToken)
                    ?? throw new McpException($"There is no token {query.Id}.")
            );
        var filter = RecordJson.Read<Filters>(query.Filter, "filter");
        var page = await honeytokensService.GetPageAsync(
            new HoneytokensQuery(filter.Search, RecordTable.Sort(query.Sort, Columns), query.Page, query.Limit),
            cancellationToken
        );
        return RecordTable.From(page.Honeytokens, Row);
    }

    public async Task<object> GetAsync(string[] ids, CancellationToken cancellationToken)
    {
        return await RecordTable.FromAsync(ids, async id =>
            await honeytokensService.GetAsync(RecordJson.ReadId(id), cancellationToken) is { } found ? Row(found) : null
        );
    }

    public async Task<object> SetAsync(RecordChange change, CancellationToken cancellationToken)
    {
        var values = RecordJson.Read<Values>(change.Values, "values");
        if (change.Filter is not null)
            throw new MalformedCallException("Tokens are changed by filter ids only.");
        if (change.Ids.Length == 0)
        {
            if (values.Value is null || values.Deleted)
                throw new MalformedCallException("Give filter ids to change tokens, or a value for a new one.");
            var created = await honeytokensService.CreateAsync(values.Value, values.In, cancellationToken);
            RecordJson.EnsureDone(created.Errors);
            return await GetAsync([.. created.Ids.Select(x => x.ToString())], cancellationToken);
        }

        if (values.Value is not null)
            throw new MalformedCallException("The value of a token does not change: delete it and create another.");
        if (values.Deleted == values.In is not null)
            throw new MalformedCallException("Give either in or deleted true.");
        long[] ids = [.. change.Ids.Select(RecordJson.ReadId)];
        if (values.Deleted)
            return new { Deleted = await honeytokensService.DeleteAsync(ids, cancellationToken) };
        RecordJson.EnsureDone((await honeytokensService.SetFieldsAsync(ids, values.In!, cancellationToken)).Errors);
        return await GetAsync(change.Ids, cancellationToken);
    }

    private static Dictionary<string, object?> Row(HoneytokenDto x)
    {
        return new Dictionary<string, object?>
        {
            ["id"] = x.Id,
            ["value"] = x.Value,
            ["in"] = x.Fields,
            ["requests"] = x.Requests,
            ["lastSeen"] = RecordTable.Time(x.LastSeenAt),
            ["searchingPast"] = x.Searching ? true : null,
            ["by"] = x.CreatedBy,
            ["created"] = RecordTable.Time(x.CreatedAt),
        };
    }

    internal sealed record Filters
    {
        public string? Search { get; init; }
    }

    internal sealed record Values
    {
        public string? Value { get; init; }
        public HoneytokenFields[]? In { get; init; }
        public bool Deleted { get; init; }
    }
}
