using System.Text.Json.Nodes;
using Honeyslop.Admin.Core.Contracts;
using Honeyslop.Admin.Core.Enums;
using Honeyslop.Admin.Core.Extensions;
using Honeyslop.Admin.Core.Services;
using Honeyslop.Admin.Views;
using Honeyslop.Common;
using Honeyslop.Data.Entities;
using Honeyslop.Data.Enums;
using ModelContextProtocol;

namespace Honeyslop.Admin.Mcp.Records;

public sealed class EntryRecords(IEntriesService entriesService, IViewBuilder views) : IRecords
{
    internal const string Readable =
        "entries: cached responses. filter host, path, state Queued|Generating|Ready|Failed|Expired, origin Written by a person|Guided, by the model with a comment|Generated, by the model alone. Expired ones only show with that state. By id also with its honeytokens and with what is encoded in its texts decoded";

    internal const string Writable = """
        entries: state "Expired" | response {status, headers {name: value}, body} replaces it | guidance "text" has the model write it again | delayMs 0-600000 | noise Tier1|Tier2|Tier3, 10-40 MB of zeros instead of the response, needs noiseEnabled
         without a filter creates one: method, host, path and a response, or guidance with requestHeaders and requestBody for the model to answer. For static files instead: static true and a response or guidance, nothing else; it is served once it is the staticEntryId in settings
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
        ["lastHit"] = EntryColumn.LastHit,
    };

    public RecordKind Kind => RecordKind.Entries;
    public string ReadReference => Readable;
    public string WriteReference => Writable;

    public async Task<object> GetAsync(RecordQuery query, CancellationToken cancellationToken)
    {
        query.EnsureOnly(query.Id is null, sort: query.Id is null, page: query.Id is null);
        if (query.Id is not null)
            return await GetOneAsync(RecordJson.ReadId(query.Id), cancellationToken);
        var filter = RecordJson.Read<Filters>(query.Filter, "filter");
        var page = await entriesService.GetPageAsync(
            new EntriesQuery(filter.ToFilter(), RecordTable.Sort(query.Sort, Columns), query.Page, query.Limit),
            cancellationToken
        );
        return new { page.Totals, Entries = RecordTable.From(page.Entries, Row) };
    }

    public async Task<object> GetAsync(string[] ids, CancellationToken cancellationToken)
    {
        return await RecordTable.FromAsync(ids, async id =>
            await entriesService.GetAsync(RecordJson.ReadId(id), cancellationToken) is { } details
                ? Row(details.Entry)
                : null
        );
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
            return await ShowAsync(created.Ids, [], cancellationToken);
        }

        if (values.IsNew)
            throw new MalformedCallException(
                "method, host, path, static, requestHeaders and requestBody are only for a new entry, without a filter."
            );
        if (change.Values.Count == 0)
            throw new MalformedCallException("There is nothing to set.");
        if (values.State is not null)
            return await ExpireAsync(change, cancellationToken);

        var asked = change.Filter is null
            ? Ids(change)
            : await FindAsync(MatchingFilter(change.Filter), cancellationToken);
        var before = new Dictionary<string, long>();
        if (values.Response is not null || values.Guidance.Given)
        {
            if (asked.Length <= MaxShown)
            {
                var entries = await LoadAsync(asked, cancellationToken);
                if (entries.Length == 0)
                    throw new McpException($"There is no entry {string.Join(", ", asked)}.");
                before = entries
                    .GroupBy(x => Convert.ToHexString(x.KeyHash))
                    .ToDictionary(x => x.Key, x => x.First().Id);
            }
        }

        var changed = values switch
        {
            { Response: { } written } => await entriesService.ReplaceAsync(
                asked,
                written.ToDto(),
                values.ToServing(),
                cancellationToken
            ),
            { Guidance: { Given: true, Value: var guidance } } => await entriesService.RegenerateAsync(
                asked,
                guidance,
                values.ToServing(),
                cancellationToken
            ),
            _ => await entriesService.SetServingAsync(asked, values.ToServing(), cancellationToken),
        };
        RecordJson.EnsureDone(changed.Errors);
        return await ShowAsync(changed.Ids, before, cancellationToken, asked);
    }

    internal static Dictionary<string, object?> Row(Entry entry)
    {
        var row = new Dictionary<string, object?>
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
            ["noise"] = entry.Noise,
            ["created"] = RecordTable.Time(entry.CreatedAt),
        };
        if (entry.Status != EntryStatus.Pending)
            return row;
        row["requested"] = RecordTable.Time(entry.RequestedAt);
        row["claimed"] = RecordTable.Time(entry.ClaimedAt);
        row["generator"] = entry.Generator;
        row["attempts"] = entry.Attempts;
        return row;
    }

    private async Task<object> ExpireAsync(RecordChange change, CancellationToken cancellationToken)
    {
        if (change.Filter is not null)
            return new
            {
                Expired = await entriesService.ExpireMatchingAsync(MatchingFilter(change.Filter), cancellationToken),
            };
        var ids = Ids(change);
        var expired = await entriesService.ExpireAsync(ids, cancellationToken);
        return new
        {
            Expired = expired,
            AlreadyExpiredOrUnknown = expired < ids.Length ? ids.Length - expired : (int?)null,
        };
    }

    private Task<EntryChangeDto> CreateAsync(Values values, CancellationToken cancellationToken)
    {
        var addressed = values.Method is not null || values.Host is not null || values.Path is not null;
        var forModel = values.RequestHeaders is not null || values.RequestBody is not null;
        if (values.Static)
        {
            if (addressed || forModel)
                throw new MalformedCallException(
                    "An entry for static files has no request: leave out method, host, path, requestHeaders and requestBody."
                );
            return values.Response is not null
                ? entriesService.CreateForStaticWithResponseAsync(
                    values.Response.ToDto(),
                    values.ToServing(),
                    cancellationToken
                )
                : entriesService.CreateForStaticAsync(values.Guidance.Value, values.ToServing(), cancellationToken);
        }

        if (values is not { Method: { } method, Host: { } host, Path: { } path })
            throw new MalformedCallException(
                "Give a filter to change entries. A new entry needs method, host and path, or static true."
            );
        if (values.Response is null)
            return entriesService.CreateAsync(
                new EntryRequestDto(
                    method,
                    host,
                    path,
                    Lines(values.RequestHeaders),
                    RecordJson.Text(values.RequestBody)
                ),
                values.Guidance.Value,
                values.ToServing(),
                cancellationToken
            );
        if (forModel)
            throw new MalformedCallException(
                "requestHeaders and requestBody only help the model: leave them out when you give the response."
            );
        return entriesService.CreateWithResponseAsync(
            new EntryAddressDto(method, host, path),
            values.Response.ToDto(),
            values.ToServing(),
            cancellationToken
        );
    }

    private async Task<long[]> FindAsync(EntryFilter filter, CancellationToken cancellationToken)
    {
        var found = (
            await entriesService.GetPageAsync(new EntriesQuery(filter, PageSize: MaxFiltered), cancellationToken)
        ).Entries;
        return found.Total switch
        {
            0 => throw new McpException("No entry matches the filter."),
            > MaxFiltered => throw new McpException(
                $"{found.Total} entries match the filter, at most {MaxFiltered} can be changed at once: narrow it. Only state Expired takes any number."
            ),
            _ => [.. found.Items.Select(x => x.Id)],
        };
    }

    private async Task<object> ShowAsync(
        long[] ids,
        Dictionary<string, long> before,
        CancellationToken cancellationToken,
        long[]? asked = null
    )
    {
        if (ids.Length > MaxShown || asked?.Length > MaxShown)
            return new
            {
                Changed = ids.Length,
                Asked = asked?.Length,
                Ids = ids,
            };
        var entries = await LoadAsync(ids, cancellationToken);
        var keys = entries.Select(x => Convert.ToHexString(x.KeyHash)).ToHashSet();
        long[] skipped =
        [
            .. (asked ?? []).Except(ids).Except(before.Where(x => keys.Contains(x.Key)).Select(x => x.Value)),
        ];
        return RecordTable.From(
            [
                .. entries.Select(x => new Dictionary<string, object?>(Row(x))
                {
                    ["replaces"] = before.TryGetValue(Convert.ToHexString(x.KeyHash), out var replaced)
                        ? replaced
                        : null,
                }),
            ],
            ids.Length
        ) with
        {
            Skipped = skipped.Length > 0 ? skipped : null,
        };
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
        var view = await views.GetEntryAsync(id, cancellationToken)
            ?? throw new McpException($"There is no entry {id}.");
        var entry = view.Entry;
        var notes = new RecordNotes()
            .Add("host", view.Notes.Host)
            .Add("path", view.Notes.Target)
            .Add("requestHeaders", view.Notes.RequestHeaders)
            .Add("requestBody", view.Notes.RequestBody)
            .Add(entry.ResponseHeaders, view.Notes.Response);
        return new
        {
            entry.Id,
            entry.State,
            CurrentId = view.CurrentId == entry.Id ? null : view.CurrentId,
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
                    Headers = entry
                        .ResponseHeaders.GroupBy(x => x.Name)
                        .ToDictionary(x => x.Key, x => string.Join(", ", x.Select(y => y.Value))),
                    Body = entry.ResponseBody,
                },
            Decoded = notes.Decoded(),
            Tokens = notes.Tokens(view.Honeytokens, []),
            view.Output,
            DelayMs = entry.ResponseDelayMilliseconds,
            entry.Noise,
            entry.Hits,
            LastHit = RecordTable.Time(entry.LastHitAt),
            FirstClient = entry.ClientIp,
            Country = view.Country?.Name,
            Favorite = view.Favorite ? true : (bool?)null,
            entry.UserAgent,
            entry.Attempts,
            Exhausted = entry.Exhausted ? true : (bool?)null,
            entry.Error,
            entry.ClaimedBy,
            Claimed = RecordTable.Time(entry.ClaimedAt),
            Requested = RecordTable.Time(entry.RequestedAt),
            entry.Model,
            entry.Generator,
            entry.PromptTokens,
            entry.CompletionTokens,
            entry.GenerationMs,
            entry.ChangedBy,
            Created = RecordTable.Time(entry.CreatedAt),
            Generated = RecordTable.Time(entry.GeneratedAt),
        };
    }

    private static long[] Ids(RecordChange change)
    {
        return [.. change.Ids.Select(RecordJson.ReadId).Distinct()];
    }

    private static EntryFilter MatchingFilter(JsonObject json)
    {
        var filters = RecordJson.Read<Filters>(json, "filter");
        var filter = filters.ToFilter();
        if (filter.IsEmpty != filters.All)
            throw new MalformedCallException(
                "Filter by host, path, state or origin, by ids, or by {\"all\": true} alone for every entry."
            );
        return filter;
    }

    private static string? Lines(JsonNode? headers)
    {
        return headers is JsonObject named
            ? string.Join('\n', named.Select(x => $"{x.Key}: {RecordJson.Text(x.Value)}"))
            : RecordJson.Text(headers);
    }

    internal sealed record Filters
    {
        public string? Host { get; init; }
        public string? Path { get; init; }
        public EntryState? State { get; init; }
        public EntryOrigin? Origin { get; init; }
        public bool All { get; init; }

        public EntryFilter ToFilter()
        {
            return new EntryFilter(Host, Path, State, Origin);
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

        public ServingChange ToServing()
        {
            return new ServingChange(DelayMs, Noise);
        }

        [System.Text.Json.Serialization.JsonIgnore]
        public bool IsNew =>
            Static || (Method ?? Host ?? Path) is not null || (RequestHeaders ?? RequestBody) is not null;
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
                [.. (Headers ?? []).Select(x => new ResponseHeader { Name = x.Key, Value = x.Value })],
                RecordJson.Text(Body) ?? string.Empty
            );
        }
    }
}
