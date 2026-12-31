using System.Text.Json;
using Honeyslop.Admin.Core.Access;
using Honeyslop.Admin.Core.Clients;
using Honeyslop.Admin.Core.Contracts;
using Honeyslop.Admin.Core.Enums;
using Honeyslop.Admin.Core.Extensions;
using Honeyslop.Admin.Core.Options;
using Honeyslop.Admin.Core.Text;
using Honeyslop.Data.Contracts;
using Honeyslop.Data.Entities;
using Honeyslop.Data.Enums;
using Honeyslop.Data.Repositories;
using Honeyslop.Data.Requests;
using Honeyslop.Reports;
using Honeyslop.Reports.Contracts;
using Microsoft.Extensions.Options;

namespace Honeyslop.Admin.Core.Services.Internals;

internal sealed partial class ClientsService(
    IRequestRepository requestRepository,
    IEntryRepository entryRepository,
    IAbuseReportRepository abuseReportRepository,
    ISettingsRepository settingsRepository,
    IBlockedAbuseContactRepository blockedContactRepository,
    IAbuseReportBounceRepository bounceRepository,
    IClientDelayRepository clientDelayRepository,
    IClientNoiseRepository clientNoiseRepository,
    IClientFavoriteRepository clientFavoriteRepository,
    IClientSettingsRepository clientSettingsRepository,
    IClientProbeRepository clientProbeRepository,
    IDelayLearningJobRepository delayLearningJobRepository,
    IRequestArchiveBuilder archiveBuilder,
    ICountryLookup countryLookup,
    IWhoisLookup whoisLookup,
    IOptions<AbuseReportOptions> reportOptions,
    IAccessGuard access,
    IServerTimeRepository serverTime,
    ILogger<ClientsService> logger
) : IClientsService
{
    public async Task<ClientsPageDto> GetPageAsync(ClientsQuery query, CancellationToken cancellationToken)
    {
        await access.EnsureCanReadAsync(cancellationToken);
        var page = Math.Max(0, query.Page);
        var asOf = await serverTime.GetNowAsync(cancellationToken);
        var since = query.Days > 0 ? asOf.AddDays(-query.Days) : DateTimeOffset.MinValue;
        string[]? only = query.FavoritesOnly ? await clientFavoriteRepository.GetAllAsync(cancellationToken) : null;
        var total = await requestRepository.CountClientsAsync(since, only, cancellationToken);
        var (order, direction) = query.Sort.ToOrder();
        var clients = await requestRepository.GetClientsAsync(
            since,
            only,
            order,
            direction,
            page,
            query.PageSize,
            cancellationToken
        );
        var learning = (await settingsRepository.GetAsync(null, cancellationToken)).Honeyslop.AutoDelayEnabled;
        return new ClientsPageDto(
            new PagedDto<ClientActivity>(clients, total, page, query.PageSize),
            countryLookup.FindAll(clients.Select(x => x.ClientIp)),
            await clientDelayRepository.FindAllAsync(clients.Select(x => x.ClientIp), cancellationToken),
            learning
                ? await clientProbeRepository.FindAllAsync(clients.Select(x => x.ClientIp), cancellationToken)
                : new Dictionary<string, int>(),
            await clientFavoriteRepository.FindAllAsync(clients.Select(x => x.ClientIp), cancellationToken),
            asOf
        );
    }

    public async Task<ClientDto?> GetAsync(string ip, CancellationToken cancellationToken)
    {
        await access.EnsureCanReadAsync(cancellationToken);
        if (await FindAsync(ip, cancellationToken) is not { } known)
            return null;
        ip = known.Ip;
        var settings = (await settingsRepository.GetAsync(null, cancellationToken)).Honeyslop;
        var delay = await clientDelayRepository.GetOrDefaultAsync(ip, cancellationToken);
        var learned = settings.AutoDelayEnabled
            ? await clientProbeRepository.GetOrDefaultAsync(ip, cancellationToken)
            : null;
        var noise = settings.NoiseEnabled ? await clientNoiseRepository.GetOrDefaultAsync(ip, cancellationToken) : null;
        return new ClientDto(
            ip,
            countryLookup.Find(ip),
            known.Summary,
            delay?.ResponseDelayMilliseconds,
            learned?.DelayMilliseconds,
            learned?.TimeoutMilliseconds,
            settings.NoiseEnabled,
            noise?.Tier,
            await clientFavoriteRepository.AnyAsync(ip, cancellationToken)
        );
    }

    public async Task<ClientAbuseDto?> GetAbuseAsync(string ip, CancellationToken cancellationToken)
    {
        await access.EnsureCanReadAsync(cancellationToken);
        if (await FindAsync(ip, cancellationToken) is not { } known)
            return null;
        (ip, var summary) = known;
        var whois = await TryLookupAsync(ip, cancellationToken);
        var (reports, newSinceLastSent) = await LoadReportsAsync(ip, cancellationToken);
        AbuseDraftDto? draft = null;
        if (access.Viewer.CanOperate && summary is not null)
        {
            var archived = Math.Min(summary.Requests, AbuseLetters.MaxAttachedRequests);
            draft = new AbuseDraftDto(
                await WriteLetterAsync(summary, whois, cancellationToken),
                await DefaultSenderNameAsync(cancellationToken),
                reportOptions.Value.FromAddress,
                archived,
                RequestLogArchive.FileName(ip)
            );
        }

        var blocked = await BlockedContactsAsync(whois, cancellationToken);
        var bounces = whois is { AbuseContacts.Length: > 0 }
            ? await bounceRepository.GetContactsAsync(
                [.. whois.AbuseContacts.Select(x => x.Trim().ToLowerInvariant())],
                cancellationToken
            )
            : [];
        return new ClientAbuseDto(
            ip,
            whois,
            [.. reports.Select(x => x.ToRow(access.Viewer))],
            newSinceLastSent,
            draft,
            blocked,
            [.. bounces.Select(x => x.ToDto([.. blocked.Select(y => y.ToLowerInvariant())]))]
        );
    }

    public async Task<RequestLogArchive?> GetArchiveAsync(string ip, CancellationToken cancellationToken)
    {
        access.EnsureCanOperate();
        if (await FindAsync(ip, cancellationToken) is not { } known)
            return null;
        return await archiveBuilder.BuildAsync(known.Ip, AbuseLetters.MaxAttachedRequests, cancellationToken);
    }

    public async Task<ReportRequestDto> ReportAsync(string ip, string? senderName, CancellationToken cancellationToken)
    {
        access.EnsureCanOperate();
        if (await FindAsync(ip, cancellationToken) is not { Ip: var client, Summary: { } summary })
            return new ReportRequestDto(ReportOutcome.NotFound);
        ip = client;

        var (reports, newSinceLastSent) = await LoadReportsAsync(ip, cancellationToken);
        if (reports.FirstOrDefault(x => x.Status == AbuseReportStatus.Pending) is { } pending)
            return new ReportRequestDto(ReportOutcome.AlreadyQueued, pending.Id);
        if (reports.Any(x => x.Status == AbuseReportStatus.Sent) && newSinceLastSent == 0)
            return new ReportRequestDto(ReportOutcome.AlreadyReported);

        var whois = await TryLookupAsync(ip, cancellationToken);
        if (whois is not { AbuseContacts.Length: > 0 })
            return new ReportRequestDto(ReportOutcome.NoContact);
        var blocked = await BlockedContactsAsync(whois, cancellationToken);
        string[] recipients = [.. whois.AbuseContacts.Except(blocked)];
        if (recipients.Length == 0)
            return new ReportRequestDto(ReportOutcome.Blocked);

        var letter = await WriteLetterAsync(summary, whois, cancellationToken);
        var now = await serverTime.GetNowAsync(cancellationToken);
        var report = new AbuseReport
        {
            ClientIp = ip,
            Recipients = recipients,
            Subject = letter.Subject,
            Body = letter.Body,
            RequestedBy = access.Viewer.Name ?? "admin",
            SenderName = SenderName.Clean(senderName) ?? await DefaultSenderNameAsync(cancellationToken),
            Status = AbuseReportStatus.Pending,
            CreatedAt = now,
            UpdatedAt = now,
        };
        return await abuseReportRepository.TryAddAsync(report, cancellationToken)
            ? new ReportRequestDto(ReportOutcome.Queued, report.Id)
            : new ReportRequestDto(ReportOutcome.AlreadyQueued);
    }

    public async Task<ClientChangeDto> SetAsync(
        string ip,
        ServingChange serving,
        bool? favorite,
        CancellationToken cancellationToken
    )
    {
        access.EnsureCanOperate();
        var errors = new Dictionary<string, string>();
        var client = ClientAddress.ParseOrDefault(ip);
        if (client is null)
            errors["Ip"] = "Must be an IP address.";
        await serving.CheckAsync(errors, settingsRepository, cancellationToken);
        if (client is not null && errors.Count == 0)
            await clientSettingsRepository.SetAsync(
                client,
                serving.DelayMilliseconds,
                serving.Noise,
                favorite,
                access.Viewer.Name,
                await serverTime.GetNowAsync(cancellationToken),
                cancellationToken
            );
        return new ClientChangeDto(errors);
    }

    public async Task<ClientDelaysChangeDto> ResetResponseDelaysAsync(CancellationToken cancellationToken)
    {
        access.EnsureCanOperate();
        return new ClientDelaysChangeDto(await clientDelayRepository.ClearAsync(cancellationToken));
    }

    public async Task<ClientDelaysChangeDto> RelearnDelaysAsync(CancellationToken cancellationToken)
    {
        access.EnsureCanOperate();
        await delayLearningJobRepository.ClearAsync(cancellationToken);
        var forgotten = await clientProbeRepository.ClearAsync(cancellationToken);
        string[] clients = [.. (await requestRepository.GetClientIpsAsync(cancellationToken)).Where(x => x.Length > 0)];
        await delayLearningJobRepository.EnqueueAsync(
            clients,
            await serverTime.GetNowAsync(cancellationToken),
            cancellationToken
        );
        return new ClientDelaysChangeDto(forgotten);
    }

    private async Task<KnownClient?> FindAsync(string ip, CancellationToken cancellationToken)
    {
        if (ClientAddress.ParseOrDefault(ip) is not { } client)
            return null;
        var summary = await requestRepository.GetClientOrDefaultAsync(client, cancellationToken);
        return summary is not null || await entryRepository.AnyFromClientAsync(client, cancellationToken)
            ? new KnownClient(client, summary)
            : null;
    }

    private async Task<(AbuseReport[] Reports, int NewSinceLastSent)> LoadReportsAsync(
        string ip,
        CancellationToken cancellationToken
    )
    {
        var reports = await abuseReportRepository.GetByClientAsync(ip, cancellationToken);
        var lastSent = reports.FirstOrDefault(x => x.Status == AbuseReportStatus.Sent);
        var newSinceLastSent = lastSent?.LastRequestId is { } lastRequestId
            ? await requestRepository.CountAsync(new RequestFilter(ip, AfterId: lastRequestId), cancellationToken)
            : 0;
        return (reports, newSinceLastSent);
    }

    private async Task<WhoisDto?> TryLookupAsync(string ip, CancellationToken cancellationToken)
    {
        try
        {
            return await whoisLookup.LookupAsync(ip, cancellationToken);
        }
        catch (Exception exception)
            when (exception is HttpRequestException or JsonException or TaskCanceledException
                && !cancellationToken.IsCancellationRequested
            )
        {
            LogLookupFailed(logger, ip, exception);
            return null;
        }
    }

    private async Task<LetterDto> WriteLetterAsync(
        ClientActivity summary,
        WhoisDto? whois,
        CancellationToken cancellationToken
    )
    {
        var latest = await requestRepository.GetPageAsync(
            new RequestFilter(summary.ClientIp),
            null,
            0,
            AbuseLetters.LatestRequests,
            cancellationToken
        );
        return AbuseLetters.Write(summary, latest, whois);
    }

    private async Task<string[]> BlockedContactsAsync(WhoisDto? whois, CancellationToken cancellationToken)
    {
        if (whois is not { AbuseContacts.Length: > 0 })
            return [];
        string[] blocked =
        [
            .. (
                await blockedContactRepository.GetAnyOfAsync(
                    AbuseContactBlocklist.Candidates(whois.AbuseContacts),
                    cancellationToken
                )
            ).Select(x => x.Contact),
        ];
        return [.. whois.AbuseContacts.Where(x => AbuseContactBlocklist.Blocks(blocked, x))];
    }

    private async Task<string?> DefaultSenderNameAsync(CancellationToken cancellationToken)
    {
        var personal = access.Viewer.UserId is { } userId
            ? (await settingsRepository.GetAsync(userId, cancellationToken)).User?.SenderName
            : null;
        return personal ?? reportOptions.Value.DefaultSenderName;
    }

    [LoggerMessage(LogLevel.Warning, "WHOIS lookup of {clientIp} failed")]
    static partial void LogLookupFailed(ILogger<ClientsService> logger, string clientIp, Exception exception);

    private sealed record KnownClient(string Ip, ClientActivity? Summary);
}
