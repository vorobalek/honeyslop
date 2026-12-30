using System.Text.Json;
using System.Text.Json.Nodes;
using Honeyslop.Admin.Core.Contracts;
using Honeyslop.Admin.Core.Enums;
using Honeyslop.Admin.Core.Services;
using Honeyslop.Data.Entities;
using Honeyslop.Data.Enums;
using ModelContextProtocol;

namespace Honeyslop.Admin.Mcp.Records;

public sealed class RequestRecords(IRequestsService requestsService) : ReadOnlyRecords
{
    internal const string Readable =
        """
        requests: the log. filter client, host, path, method, userAgent, outcome Hit|Generated|Fallback|Static|Abandoned|Error|Waiting|Noise, entry, since, until
         by counts them in groups, largest first
        """;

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
        ["durationMs"] = RequestColumn.Duration
    };

    public override RecordKind Kind => RecordKind.Requests;
    public override string ReadReference => Readable;

    public override async Task<object> GetAsync(RecordQuery query, CancellationToken cancellationToken)
    {
        query.EnsureOnly(query.Id is null, query.Id is null, query is { Id: null, By: null }, query is { Id: null, By: null });
        if (query.Id is not null)
            return await GetOneAsync(RecordJson.ReadId(query.Id), cancellationToken);
        var asked = RecordJson.Read<Filters>(query.Filter, "filter");
        var filter = new RequestFilter(asked.Client, asked.Host, asked.Path, asked.Outcome, asked.Entry, null, asked.Method, asked.UserAgent, asked.Since, asked.Until);
        if (query.By is not null)
            return await CountAsync(filter, RecordJson.ReadEnum<BreakdownDimension>(query.By, "by"), query.Limit, cancellationToken);
        var page = await requestsService.GetPageAsync(new RequestsQuery(filter, RecordTable.Sort(query.Sort, Columns), query.Page, query.Limit), cancellationToken);
        return RecordTable.From(page.Requests, Row);
    }

    public override async Task<object> GetAsync(string[] ids, CancellationToken cancellationToken)
    {
        return await RecordTable.FromAsync(ids, async id => await requestsService.GetAsync(RecordJson.ReadId(id), cancellationToken) is { } details ? Row(details.Request) : null);
    }

    private async Task<object> GetOneAsync(long id, CancellationToken cancellationToken)
    {
        var details = await requestsService.GetAsync(id, cancellationToken) ?? throw new McpException($"There is no request {id}.");
        var request = details.Request;
        return new
        {
            request.Id,
            Time = RecordTable.Time(request.ReceivedAt),
            Client = request.ClientIp,
            Country = details.Country?.Name,
            details.Favorite,
            request.Method,
            request.Host,
            Path = request.Target,
            Headers = Headers(request.Headers),
            request.Body,
            request.Outcome,
            Status = request.ResponseStatus,
            Entry = request.EntryId,
            request.DurationMs,
            request.Instance
        };
    }

    private async Task<object> CountAsync(RequestFilter filter, BreakdownDimension by, int top, CancellationToken cancellationToken)
    {
        var breakdown = await requestsService.GetBreakdownAsync(new RequestsBreakdownQuery(filter, by, top), cancellationToken);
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
                        ["lastSeen"] = RecordTable.Time(x.LastSeenAt)
                    })
                ],
                breakdown.Groups.Length,
                more)
        };
    }

    private static Dictionary<string, object?> Row(RequestRecord request)
    {
        return new Dictionary<string, object?>
        {
            ["id"] = request.Id,
            ["time"] = RecordTable.Time(request.ReceivedAt),
            ["client"] = request.ClientIp,
            ["method"] = request.Method,
            ["host"] = request.Host,
            ["path"] = request.Target,
            ["userAgent"] = request.UserAgent,
            ["outcome"] = request.Outcome,
            ["status"] = request.ResponseStatus,
            ["entry"] = request.EntryId,
            ["durationMs"] = request.DurationMs
        };
    }

    private static object? Headers(string? headers)
    {
        try
        {
            return headers is null ? null : JsonNode.Parse(headers);
        }
        catch (JsonException)
        {
            return headers;
        }
    }

    internal sealed record Filters
    {
        public string? Client { get; init; }
        public string? Host { get; init; }
        public string? Path { get; init; }
        public string? Method { get; init; }
        public string? UserAgent { get; init; }
        public RequestOutcome? Outcome { get; init; }
        public long? Entry { get; init; }
        public DateTimeOffset? Since { get; init; }
        public DateTimeOffset? Until { get; init; }
    }
}
