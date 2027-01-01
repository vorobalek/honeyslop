using System.Text.Json;
using Honeyslop.Admin.Core.Contracts;
using Honeyslop.Admin.Core.Enums;
using Honeyslop.Admin.Core.Services;
using Honeyslop.Admin.Views;
using Honeyslop.Common;
using Honeyslop.Data.Entities;
using Honeyslop.Data.Enums;
using Honeyslop.Data.Honeytokens;
using ModelContextProtocol;

namespace Honeyslop.Admin.Mcp.Records;

public sealed class RequestRecords(
    IRequestsService requestsService,
    IHoneytokensService honeytokensService,
    IViewBuilder views
) : IRecords
{
    internal const string Readable = """
        requests: the log. filter client, host, path, method GET or several GET,POST, userAgent, outcome Hit|Generated|Fallback|Static|Abandoned|Error|Waiting|Noise or several Hit,Noise, entry, token, since, until. tokens: the ids of its honeytokens and where they are. By id also with the response as it was sent, and with what is encoded in its texts decoded
         by counts them in groups, largest first
        """;

    internal const string Writable =
        "requests: filter ids. deleted true removes them from the log and from every count for good";

    private static readonly Dictionary<string, RequestColumn> Columns = new(StringComparer.OrdinalIgnoreCase)
    {
        ["time"] = RequestColumn.Time,
        ["client"] = RequestColumn.Client,
        ["method"] = RequestColumn.Method,
        ["host"] = RequestColumn.Host,
        ["path"] = RequestColumn.Path,
        ["userAgent"] = RequestColumn.UserAgent,
        ["outcome"] = RequestColumn.Outcome,
        ["status"] = RequestColumn.Code,
        ["durationMs"] = RequestColumn.Duration,
    };

    public RecordKind Kind => RecordKind.Requests;
    public string ReadReference => Readable;
    public string WriteReference => Writable;

    public async Task<object> GetAsync(RecordQuery query, CancellationToken cancellationToken)
    {
        query.EnsureOnly(
            query.Id is null,
            query.Id is null,
            query is { Id: null, By: null },
            query is { Id: null, By: null }
        );
        if (query.Id is not null)
            return await GetOneAsync(RecordJson.ReadId(query.Id), cancellationToken);
        var asked = RecordJson.Read<Filters>(query.Filter, "filter");
        var filter = new RequestFilter(
            asked.Client,
            asked.Host,
            asked.Path,
            asked.Outcome,
            asked.Entry,
            null,
            asked.Method,
            asked.UserAgent,
            asked.Since,
            asked.Until,
            asked.Token
        );
        if (query.By is not null)
            return await CountAsync(
                filter,
                RecordJson.ReadEnum<BreakdownDimension>(query.By, "by"),
                query.Limit,
                cancellationToken
            );
        var page = await requestsService.GetPageAsync(
            new RequestsQuery(filter, RecordTable.Sort(query.Sort, Columns), query.Page, query.Limit),
            cancellationToken
        );
        return RecordTable.From(page.Requests, x =>
            Row(
                x,
                page.Countries.GetValueOrDefault(x.ClientIp),
                page.Favorites.Contains(x.ClientIp),
                page.Honeytokens.GetValueOrDefault(x.Id)?.ToDictionary(y => y.Id, y => y.Found)
            )
        );
    }

    public async Task<object> GetAsync(string[] ids, CancellationToken cancellationToken)
    {
        return await RecordTable.FromAsync(ids, async id =>
            await requestsService.GetAsync(RecordJson.ReadId(id), cancellationToken) is { } details
                ? Row(
                    details.Request,
                    details.Country,
                    details.Favorite,
                    (await honeytokensService.GetFoundAsync(details.Request.Id, cancellationToken)).ToDictionary(
                        x => x.Honeytoken.Id,
                        x => x.Found
                    )
                )
                : null
        );
    }

    public async Task<object> SetAsync(RecordChange change, CancellationToken cancellationToken)
    {
        var values = RecordJson.Read<Values>(change.Values, "values");
        if (change.Filter is not null || change.Ids.Length == 0)
            throw new MalformedCallException("Requests are deleted by filter ids only.");
        if (!values.Deleted)
            throw new MalformedCallException("Requests do not change: they are only deleted, with deleted true.");
        return new
        {
            Deleted = await requestsService.DeleteAsync([.. change.Ids.Select(RecordJson.ReadId)], cancellationToken),
        };
    }

    private async Task<object> GetOneAsync(long id, CancellationToken cancellationToken)
    {
        var view = await views.GetRequestAsync(id, cancellationToken)
            ?? throw new McpException($"There is no request {id}.");
        var request = view.Request;
        // Where the request has honeytokens is known since it was logged, and not all of it was kept.
        var notes = new RecordNotes();
        if (view.Response is { } response)
            notes.Add(response.Headers, view.Notes.Response);
        var tokens = notes.Tokens(view.Honeytokens, view.Found);
        notes.Add("path", view.Notes.Target);
        foreach (var header in view.Headers)
            notes.Add($"headers.{header.Name}", header.Notes);
        notes.Add("body", view.Notes.Body);
        return new
        {
            request.Id,
            Time = RecordTable.Time(request.ReceivedAt),
            Client = request.ClientIp,
            Country = view.Country?.Name,
            view.Favorite,
            request.Method,
            request.Host,
            Path = request.Target,
            Headers = view.Headers.Length > 0
                ? string.Join('\n', view.Headers.Select(x => new LoggedHeader(x.Name, x.Value)))
                : null,
            request.Body,
            request.Outcome,
            Status = request.ResponseStatus,
            Entry = request.EntryId,
            Response = view.Response is { } sent
                ? new
                {
                    sent.Status,
                    Headers = sent
                        .Headers.GroupBy(x => x.Name)
                        .ToDictionary(x => x.Key, x => string.Join(", ", x.Select(y => y.Value))),
                    sent.Body,
                    sent.Noise,
                    CutShort = request.ResponseStatus == RequestRecord.ClientClosedRequest ? true : (bool?)null,
                }
                : null,
            Decoded = notes.Decoded(),
            Tokens = tokens,
            request.DurationMs,
            request.Instance,
        };
    }

    private async Task<object> CountAsync(
        RequestFilter filter,
        BreakdownDimension by,
        int top,
        CancellationToken cancellationToken
    )
    {
        var breakdown = await requestsService.GetBreakdownAsync(
            new RequestsBreakdownQuery(filter, by, top),
            cancellationToken
        );
        var column = JsonNamingPolicy.CamelCase.ConvertName(by.ToString());
        var more = breakdown.Groups.Length == top ? "there may be more groups: raise limit or narrow the filter" : null;
        return new
        {
            breakdown.Requests,
            Groups = RecordTable.From(
                [
                    .. breakdown.Groups.Select(x => new Dictionary<string, object?>
                    {
                        [column] = x.Key,
                        ["country"] = x.Country?.Name ?? (by == BreakdownDimension.Country ? x.Key : null),
                        ["requests"] = x.Requests,
                        ["clients"] = x.Clients,
                        ["firstSeen"] = RecordTable.Time(x.FirstSeenAt),
                        ["lastSeen"] = RecordTable.Time(x.LastSeenAt),
                    }),
                ],
                breakdown.Groups.Length,
                more
            ),
        };
    }

    private static Dictionary<string, object?> Row(
        RequestRecord request,
        CountryDto? country,
        bool favorite,
        Dictionary<long, HoneytokenFields[]>? tokens
    )
    {
        return new Dictionary<string, object?>
        {
            ["id"] = request.Id,
            ["time"] = RecordTable.Time(request.ReceivedAt),
            ["client"] = request.ClientIp,
            ["country"] = country?.Name,
            ["favorite"] = favorite ? true : null,
            ["method"] = request.Method,
            ["host"] = request.Host,
            ["path"] = request.Target,
            ["userAgent"] = request.UserAgent,
            ["outcome"] = request.Outcome,
            ["status"] = request.ResponseStatus,
            ["entry"] = request.EntryId,
            ["tokens"] = tokens is { Count: > 0 } ? tokens : null,
            ["durationMs"] = request.DurationMs,
        };
    }

    internal sealed record Filters
    {
        public string? Client { get; init; }
        public string? Host { get; init; }
        public string? Path { get; init; }
        public string? Method { get; init; }
        public string? UserAgent { get; init; }
        public AnyOf<RequestOutcome>? Outcome { get; init; }
        public long? Entry { get; init; }
        public long? Token { get; init; }
        public DateTimeOffset? Since { get; init; }
        public DateTimeOffset? Until { get; init; }
    }

    internal sealed record Values
    {
        public bool Deleted { get; init; }
    }
}
