using System.Text.Json.Nodes;
using Honeyslop.Admin.Core.Contracts;
using Honeyslop.Admin.Core.Enums;
using Honeyslop.Admin.Core.Extensions;
using Honeyslop.Admin.Core.Services;
using Honeyslop.Data.Entities;
using Honeyslop.Data.Enums;
using ModelContextProtocol;

namespace Honeyslop.Admin.Mcp.Records;

public sealed class EntryRecords(IEntriesService entriesService) : IRecords
{
    internal const string About =
        """
        entries: cached responses. filter host, path (parts), state Queued|Generating|Ready|Failed|Expired
         set: state "Expired" | response {status, headers {name: value}, body} replaces it | guidance "text" has the model write it again | delayMs 0-600000 | noise Tier1|Tier2|Tier3, 10-40 MB of zeros instead of the response, needs noiseEnabled
         set without ids or filter creates one: method, host, path and a response, or guidance with requestHeaders and requestBody for the model to answer. For static files instead: static true and a response or guidance, nothing else; it is served once it is the staticEntryId in settings
        """;

    private const int MaxFiltered = 200;
    private const int MaxShown = 20;

    private static readonly Dictionary<string, EntryColumn> Columns = new(StringComparer.OrdinalIgnoreCase)
    {
        ["id"] = EntryColumn.Created,
        ["state"] = EntryColumn.Status,
        ["method"] = EntryColumn.Method,
        ["host"] = EntryColumn.Host,
        ["path"] = EntryColumn.Path,
        ["status"] = EntryColumn.Code,
        ["size"] = EntryColumn.Size,
        ["hits"] = EntryColumn.Hits,
        ["lastHit"] = EntryColumn.LastHit
    };

    public RecordKind Kind => RecordKind.Entries;
    public string Reference => About;

    public async Task<object> GetAsync(RecordQuery query, CancellationToken cancellationToken)
    {
        if (query.Id is not null)
            return await GetOneAsync(RecordJson.ReadId(query.Id), cancellationToken);
        var filter = RecordJson.Read<Filters>(query.Filter, "filter");
        var page = await entriesService.GetPageAsync(new EntriesQuery(filter.ToFilter(), RecordTable.Sort(query.Sort, Columns), query.Page, query.Limit), cancellationToken);
        return new
        {
            page.Totals,
            Entries = RecordTable.From(page.Entries, Row)
        };
    }

    public async Task<object> SetAsync(RecordChange change, CancellationToken cancellationToken)
    {
        var values = RecordJson.Read<Values>(change.Values, "values");
        if (values.Response is not null && values.Guidance.Given)
            throw new MalformedCallException("Give a response, or guidance for the model to write one, not both.");
        if (values.State is not null && (values.State != EntryState.Expired || change.Values.Count > 1))
            throw new MalformedCallException("state can only be set to Expired, and on its own.");
        if (values.Response is { } response && (response.Status is null || response.Body is null))
            throw new MalformedCallException("A response needs status and body.");

        if (change.Ids.Length == 0 && change.Filter is null)
        {
            var created = await CreateAsync(values, cancellationToken);
            RecordJson.EnsureDone(created.Errors);
            await SetServingAsync(created.Ids, values, $"Entry {created.Ids[0]} was created.", cancellationToken);
            return await ShowAsync(created.Ids, [], cancellationToken);
        }

        if (values.IsNew)
            throw new MalformedCallException("method, host, path, static, requestHeaders and requestBody are only for a new entry, without ids or filter.");
        if (change.Ids.Length > 0 && change.Filter is not null)
            throw new MalformedCallException("Give ids or a filter, not both.");
        if (change.Values.Count == 0)
            throw new MalformedCallException("There is nothing to set.");
        if (values.State is not null)
            return new
            {
                Expired = change.Filter is null
                    ? await entriesService.ExpireAsync(Ids(change), cancellationToken)
                    : await entriesService.ExpireMatchingAsync(MatchingFilter(change.Filter), cancellationToken)
            };

        var ids = change.Filter is null ? Ids(change) : await FindAsync(MatchingFilter(change.Filter), cancellationToken);
        var (before, done) = (new Dictionary<string, long>(), (string?)null);
        if (values.Response is not null || values.Guidance.Given)
        {
            if (ids.Length <= MaxShown)
                before = (await LoadAsync(ids, cancellationToken)).GroupBy(x => Convert.ToHexString(x.KeyHash)).ToDictionary(x => x.Key, x => x.First().Id);
            var replaced = values.Response is not null
                ? await entriesService.ReplaceAsync(ids, values.Response.ToDto(), cancellationToken)
                : await entriesService.RegenerateAsync(ids, values.Guidance.Value, cancellationToken);
            RecordJson.EnsureDone(replaced.Errors);
            (ids, done) = (replaced.Ids, $"The responses were replaced by entries {string.Join(", ", replaced.Ids)}.");
        }

        ids = await SetServingAsync(ids, values, done, cancellationToken);
        return await ShowAsync(ids, before, cancellationToken);
    }

    internal static Dictionary<string, object?> Row(Entry entry)
    {
        return new Dictionary<string, object?>
        {
            ["id"] = entry.Id,
            ["state"] = entry.State,
            ["static"] = entry.ForStatic ? true : null,
            ["method"] = entry.Method,
            ["host"] = entry.Host,
            ["path"] = entry.Target,
            ["status"] = entry.ResponseStatus,
            ["size"] = entry.ResponseBody?.Length,
            ["hits"] = entry.Hits,
            ["lastHit"] = RecordTable.Time(entry.LastHitAt),
            ["error"] = entry.Error,
            ["delayMs"] = entry.ResponseDelayMilliseconds,
            ["noise"] = entry.Noise
        };
    }

    private Task<EntryChangeDto> CreateAsync(Values values, CancellationToken cancellationToken)
    {
        var addressed = values.Method is not null || values.Host is not null || values.Path is not null;
        var forModel = values.RequestHeaders is not null || values.RequestBody is not null;
        if (values.Static)
        {
            if (addressed || forModel)
                throw new MalformedCallException("An entry for static files has no request: leave out method, host, path, requestHeaders and requestBody.");
            return values.Response is not null
                ? entriesService.CreateForStaticWithResponseAsync(values.Response.ToDto(), cancellationToken)
                : entriesService.CreateForStaticAsync(values.Guidance.Value, cancellationToken);
        }

        if (values is not { Method: { } method, Host: { } host, Path: { } path })
            throw new MalformedCallException("Give ids or a filter to change entries. A new entry needs method, host and path, or static true.");
        if (values.Response is null)
            return entriesService.CreateAsync(new EntryRequestDto(method, host, path, Lines(values.RequestHeaders), RecordJson.Text(values.RequestBody)), values.Guidance.Value, cancellationToken);
        if (forModel)
            throw new MalformedCallException("requestHeaders and requestBody only help the model: leave them out when you give the response.");
        return entriesService.CreateWithResponseAsync(new EntryAddressDto(method, host, path), values.Response.ToDto(), cancellationToken);
    }

    private async Task<long[]> SetServingAsync(long[] ids, Values values, string? done, CancellationToken cancellationToken)
    {
        // Noise comes first: it is the one the settings may refuse.
        if (values.Noise.Given)
        {
            var changed = await entriesService.SetNoiseAsync(ids, values.Noise.Value, cancellationToken);
            RecordJson.EnsureDone(changed.Errors, done);
            (ids, done) = (changed.Ids, $"{done} The noise was set.".TrimStart());
        }

        if (values.DelayMs.Given)
        {
            var changed = await entriesService.SetResponseDelayAsync(ids, values.DelayMs.Value, cancellationToken);
            RecordJson.EnsureDone(changed.Errors, done);
            ids = changed.Ids;
        }

        return ids;
    }

    private async Task<long[]> FindAsync(EntryFilter filter, CancellationToken cancellationToken)
    {
        var found = (await entriesService.GetPageAsync(new EntriesQuery(filter, PageSize: MaxFiltered), cancellationToken)).Entries;
        return found.Total switch
        {
            0 => throw new McpException("No entry matches the filter."),
            > MaxFiltered => throw new McpException($"{found.Total} entries match the filter, at most {MaxFiltered} can be changed at once: narrow it. Only state Expired takes any number."),
            _ => [.. found.Items.Select(x => x.Id)]
        };
    }

    private async Task<object> ShowAsync(long[] ids, Dictionary<string, long> before, CancellationToken cancellationToken)
    {
        if (ids.Length > MaxShown)
            return new
            {
                Changed = ids.Length,
                Ids = ids
            };
        var entries = await LoadAsync(ids, cancellationToken);
        return RecordTable.From(
            [
                .. entries.Select(x => new Dictionary<string, object?>(Row(x))
                {
                    ["replaces"] = before.TryGetValue(Convert.ToHexString(x.KeyHash), out var replaced) ? replaced : null
                })
            ],
            ids.Length);
    }

    private async Task<Entry[]> LoadAsync(long[] ids, CancellationToken cancellationToken)
    {
        var entries = new List<Entry>();
        foreach (var id in ids)
            if (await entriesService.GetAsync(id, cancellationToken) is { } details)
                entries.Add(details.Entry);
        return [.. entries];
    }

    private async Task<object> GetOneAsync(long id, CancellationToken cancellationToken)
    {
        var details = await entriesService.GetAsync(id, cancellationToken) ?? throw new McpException($"There is no entry {id}.");
        var entry = details.Entry;
        return new
        {
            entry.Id,
            entry.State,
            CurrentId = details.CurrentId == entry.Id ? null : details.CurrentId,
            Static = entry.ForStatic ? true : (bool?)null,
            entry.Method,
            entry.Host,
            Path = entry.Target,
            entry.RequestHeaders,
            entry.RequestBody,
            entry.Guidance,
            Response = entry.ResponseStatus is null
                ? null
                : new
                {
                    Status = entry.ResponseStatus,
                    Headers = entry.ResponseHeaders.GroupBy(x => x.Name).ToDictionary(x => x.Key, x => string.Join(", ", x.Select(y => y.Value))),
                    Body = entry.ResponseBody
                },
            details.Output,
            DelayMs = entry.ResponseDelayMilliseconds,
            entry.Noise,
            entry.Hits,
            LastHit = RecordTable.Time(entry.LastHitAt),
            FirstClient = entry.ClientIp,
            entry.UserAgent,
            entry.Attempts,
            entry.Error,
            entry.ClaimedBy,
            entry.Model,
            entry.Generator,
            entry.PromptTokens,
            entry.CompletionTokens,
            entry.GenerationMs,
            entry.ChangedBy,
            Created = RecordTable.Time(entry.CreatedAt),
            Generated = RecordTable.Time(entry.GeneratedAt)
        };
    }

    private static long[] Ids(RecordChange change)
    {
        return [.. change.Ids.Select(RecordJson.ReadId)];
    }

    private static EntryFilter MatchingFilter(JsonObject json)
    {
        var filters = RecordJson.Read<Filters>(json, "filter");
        var filter = filters.ToFilter();
        if (filter.IsEmpty != filters.All)
            throw new MalformedCallException("Filter by host, path or state, or by {\"all\": true} alone for every entry.");
        return filter;
    }

    private static string? Lines(JsonNode? headers)
    {
        return headers is JsonObject named ? string.Join('\n', named.Select(x => $"{x.Key}: {RecordJson.Text(x.Value)}")) : RecordJson.Text(headers);
    }

    internal sealed record Filters
    {
        public string? Host { get; init; }
        public string? Path { get; init; }
        public EntryState? State { get; init; }
        public bool All { get; init; }

        public EntryFilter ToFilter()
        {
            return new EntryFilter(Host, Path, State);
        }
    }

    internal sealed record Values
    {
        public EntryState? State { get; init; }
        public ResponseValues? Response { get; init; }
        public Optional<string> Guidance { get; init; }
        public Optional<int?> DelayMs { get; init; }
        public Optional<NoiseTier?> Noise { get; init; }
        public string? Method { get; init; }
        public string? Host { get; init; }
        public string? Path { get; init; }
        public bool Static { get; init; }
        public JsonNode? RequestHeaders { get; init; }
        public JsonNode? RequestBody { get; init; }

        [System.Text.Json.Serialization.JsonIgnore]
        public bool IsNew => Static || (Method ?? Host ?? Path) is not null || (RequestHeaders ?? RequestBody) is not null;
    }

    internal sealed record ResponseValues
    {
        public int? Status { get; init; }
        public Dictionary<string, string>? Headers { get; init; }
        public JsonNode? Body { get; init; }

        public EntryResponseDto ToDto()
        {
            return new EntryResponseDto(
                Status ?? 0,
                [
                    .. (Headers ?? []).Select(x => new ResponseHeader
                    {
                        Name = x.Key,
                        Value = x.Value
                    })
                ],
                RecordJson.Text(Body) ?? string.Empty);
        }
    }
}
