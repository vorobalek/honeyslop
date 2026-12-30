using System.Net;
using System.Text.Json;
using Honeyslop.Admin.Core.Contracts;
using Honeyslop.Admin.Core.Enums;
using Honeyslop.Admin.Core.Services;
using Honeyslop.Data.Enums;
using ModelContextProtocol;

namespace Honeyslop.Admin.Mcp.Records;

public sealed class ClientRecords(IClientsService clientsService, ISettingsService settingsService) : IRecords
{
    internal const string Readable = "clients: addresses, id is the IP. filter days (7, 0 for all), favorite";

    internal const string Writable =
        """
        clients: filter ids, the IPs. delayMs and noise as for entries but win over them, favorite. With filter {"all": true}: delayMs null clears every delay set by hand, learnedDelayMs null has Auto-Delay learn anew
        """;

    private static readonly Dictionary<string, ClientColumn> Columns = new(StringComparer.OrdinalIgnoreCase)
    {
        ["client"] = ClientColumn.Client,
        ["requests"] = ClientColumn.Requests,
        ["hosts"] = ClientColumn.Hosts,
        ["paths"] = ClientColumn.Paths,
        ["firstSeen"] = ClientColumn.FirstSeen,
        ["lastSeen"] = ClientColumn.LastSeen,
        ["userAgent"] = ClientColumn.UserAgent
    };

    public RecordKind Kind => RecordKind.Clients;
    public string ReadReference => Readable;
    public string WriteReference => Writable;

    public async Task<object> GetAsync(RecordQuery query, CancellationToken cancellationToken)
    {
        query.EnsureOnly(query.Id is null, sort: query.Id is null, page: query.Id is null);
        if (query.Id is not null)
            return await GetOneAsync(query.Id, cancellationToken);
        var filter = RecordJson.Read<Filters>(query.Filter, "filter");
        var page = await clientsService.GetPageAsync(
            new ClientsQuery(filter.Days ?? new ClientsQuery().Days, RecordTable.Sort(query.Sort, Columns), query.Page, filter.Favorite, query.Limit),
            cancellationToken);
        return RecordTable.From(page.Clients, x => new Dictionary<string, object?>
        {
            ["client"] = x.ClientIp,
            ["country"] = page.Countries.GetValueOrDefault(x.ClientIp)?.Code,
            ["requests"] = x.Requests,
            ["hosts"] = x.Hosts,
            ["paths"] = x.Targets,
            ["firstSeen"] = RecordTable.Time(x.FirstSeenAt),
            ["lastSeen"] = RecordTable.Time(x.LastSeenAt),
            ["userAgent"] = x.LastUserAgent,
            ["favorite"] = page.Favorites.Contains(x.ClientIp) ? true : null,
            ["delayMs"] = page.Delays.TryGetValue(x.ClientIp, out var delay) ? delay : null,
            ["learnedDelayMs"] = page.LearnedDelays.TryGetValue(x.ClientIp, out var learned) ? learned : null
        });
    }

    public async Task<object> GetAsync(string[] ids, CancellationToken cancellationToken)
    {
        return await RecordTable.FromAsync(ids, async ip => IPAddress.TryParse(ip, out _) && await clientsService.GetAsync(ip, cancellationToken) is { } client ? Row(client) : null);
    }

    public async Task<object> SetAsync(RecordChange change, CancellationToken cancellationToken)
    {
        var values = RecordJson.Read<Values>(change.Values, "values");
        if (change.Filter is not null)
            return await SetAllAsync(change, values, cancellationToken);
        if (change.Ids.Length == 0 || change.Values.Count == 0 || values.LearnedDelayMs.Given)
            throw new MalformedCallException("Give the IPs to change as filter ids, and delayMs, noise or favorite.");
        await Serving.EnsureAllowedAsync(settingsService, values.DelayMs, values.Noise, cancellationToken);
        var changed = new List<object>();
        var failed = new Dictionary<string, string>();
        foreach (var ip in change.Ids.Distinct())
            try
            {
                await SetOneAsync(ip, values, cancellationToken);
                changed.Add(await GetOneAsync(ip, cancellationToken));
            }
            catch (Exception exception) when (exception is McpException or MalformedCallException)
            {
                failed[ip] = exception.Message;
            }

        if (changed.Count == 0)
            throw new McpException(string.Join(' ', failed.Values.Distinct()));
        return failed.Count == 0
            ? changed
            : new
            {
                Changed = changed,
                Failed = failed
            };
    }

    private async Task SetOneAsync(string ip, Values values, CancellationToken cancellationToken)
    {
        // A client that never came is refused before anything is written for it.
        await GetOneAsync(ip, cancellationToken);
        if (values.Noise.Given)
            RecordJson.EnsureDone((await clientsService.SetNoiseAsync(ip, values.Noise.Value, cancellationToken)).Errors);
        if (values.DelayMs.Given)
            RecordJson.EnsureDone((await clientsService.SetResponseDelayAsync(ip, values.DelayMs.Value, cancellationToken)).Errors, values.Noise.Given ? "The noise was set." : null);
        if (values.Favorite is { } favorite)
            RecordJson.EnsureDone((await clientsService.SetFavoriteAsync(ip, favorite, cancellationToken)).Errors, values.Noise.Given || values.DelayMs.Given ? "The delay and noise were set." : null);
    }

    private async Task<object> SetAllAsync(RecordChange change, Values values, CancellationToken cancellationToken)
    {
        var all = RecordJson.Read<Everyone>(change.Filter, "filter").All && change.Ids.Length == 0;
        var clears = values is { Noise.Given: false, Favorite: null, DelayMs.Value: null, LearnedDelayMs.Value: null } && (values.DelayMs.Given || values.LearnedDelayMs.Given);
        if (!all || !clears)
            throw new MalformedCallException("The filter {\"all\": true} takes only delayMs null and learnedDelayMs null. To change some clients give their IPs as filter ids.");
        return new
        {
            DelaysCleared = values.DelayMs.Given ? (await clientsService.ResetResponseDelaysAsync(cancellationToken)).Changed : (int?)null,
            LearnedDelaysForgotten = values.LearnedDelayMs.Given ? (await clientsService.RelearnDelaysAsync(cancellationToken)).Changed : (int?)null
        };
    }

    private async Task<object> GetOneAsync(string ip, CancellationToken cancellationToken)
    {
        if (!IPAddress.TryParse(ip, out _))
            throw new MalformedCallException($"{ip} is not an IP.");
        var client = await clientsService.GetAsync(ip, cancellationToken) ?? throw new McpException($"{ip} never sent anything.");
        return Row(client);
    }

    private static Dictionary<string, object?> Row(ClientDto client)
    {
        return new Dictionary<string, object?>
        {
            ["client"] = client.Ip,
            ["country"] = client.Country?.Name,
            ["requests"] = client.Activity?.Requests,
            ["hosts"] = client.Activity?.Hosts,
            ["paths"] = client.Activity?.Targets,
            ["firstSeen"] = RecordTable.Time(client.Activity?.FirstSeenAt),
            ["lastSeen"] = RecordTable.Time(client.Activity?.LastSeenAt),
            ["userAgent"] = client.Activity?.LastUserAgent,
            ["favorite"] = client.Favorite,
            ["delayMs"] = client.ResponseDelayMilliseconds,
            ["learnedDelayMs"] = client.LearnedDelayMilliseconds,
            ["learnedTimeoutMs"] = client.LearnedTimeoutMilliseconds,
            ["noise"] = client.NoiseEnabled ? client.Noise : "off in the settings"
        };
    }

    internal sealed record Filters
    {
        public int? Days { get; init; }
        public bool Favorite { get; init; }
    }

    internal sealed record Everyone
    {
        public bool All { get; init; }
    }

    internal sealed record Values
    {
        public Optional<int?> DelayMs { get; init; }
        public Optional<int?> LearnedDelayMs { get; init; }
        public Optional<NoiseTier?> Noise { get; init; }
        public bool? Favorite { get; init; }
    }
}
