using Honeyslop.Admin.Core.Contracts;
using Honeyslop.Admin.Core.Extensions;
using Honeyslop.Admin.Core.Services;
using Honeyslop.Admin.Views.Contracts;
using Honeyslop.Data.Entities;
using Honeyslop.Data.Enums;
using Honeyslop.Data.Honeytokens;

namespace Honeyslop.Admin.Views.Internals;

internal sealed class ViewBuilder(
    IEntriesService entriesService,
    IRequestsService requestsService,
    IClientsService clientsService,
    IReportsService reportsService,
    IBlockedContactsService blockedContactsService,
    IGeneratorsService generatorsService,
    IVersionsService versionsService,
    IHoneytokensService honeytokensService,
    ISettingsService settingsService
) : IViewBuilder
{
    public async Task<EntriesViewDto> GetEntriesAsync(EntriesQuery query, CancellationToken cancellationToken)
    {
        var page = await entriesService.GetPageAsync(query, cancellationToken);
        return new EntriesViewDto(page.Totals, Rows(page.Entries, ToRow), page.AsOf);
    }

    public async Task<EntryViewDto?> GetEntryAsync(long id, CancellationToken cancellationToken)
    {
        if (await entriesService.GetAsync(id, cancellationToken) is not { } details)
            return null;
        var entry = details.Entry;
        var texts = await honeytokensService.NoteTextsAsync(null, id, cancellationToken);
        var notes = new EntryNotesDto(
            texts.Note(entry.Host),
            texts.Note(entry.Target),
            texts.Note(entry.RequestHeaders),
            texts.Note(entry.RequestBody),
            ResponseNotesDto.Of(entry.ResponseHeaders, entry.ResponseBody, texts)
        );
        return new EntryViewDto(
            details.Entry,
            details.Entry.State,
            details.Entry.CanPreview,
            details.Country,
            details.Favorite,
            details.CurrentId,
            details.Output,
            details.DefaultResponseDelayMilliseconds,
            details.NoiseEnabled,
            details.CanAddHoneytoken && !notes.Response.HasHoneytoken,
            notes,
            await texts.GetHoneytokensAsync(cancellationToken),
            details.AsOf
        );
    }

    public async Task<RequestsViewDto> GetRequestsAsync(RequestsQuery query, CancellationToken cancellationToken)
    {
        var page = await requestsService.GetPageAsync(query, cancellationToken);
        return new RequestsViewDto(
            Rows(page.Requests, x => ToRow(x, page.Honeytokens.GetValueOrDefault(x.Id) ?? [])),
            page.Countries,
            page.Delays,
            page.LearnedDelays,
            page.Favorites,
            page.AsOf
        );
    }

    public async Task<RequestViewDto?> GetRequestAsync(long id, CancellationToken cancellationToken)
    {
        if (await requestsService.GetAsync(id, cancellationToken) is not { } details)
            return null;
        var (request, country, favorite, response, cookies) = details;
        var texts = await honeytokensService.NoteTextsAsync(id, request.EntryId, cancellationToken);
        RequestHeaderDto[] headers =
        [
            .. LoggedHeader
                .Parse(request.Headers)
                .Select(x =>
                {
                    var value = x.IsCookie ? cookies ?? x.Value : x.Value;
                    return new RequestHeaderDto(
                        x.Name,
                        value,
                        x.IsCookie && cookies is null,
                        texts.Note(value, x.IsCookie ? HoneytokenFields.Cookies : HoneytokenFields.Headers)
                    );
                }),
        ];
        var notes = new RequestNotesDto(
            texts.Note(request.Host, HoneytokenFields.Host),
            texts.NoteTarget(request.Target),
            texts.Note(request.Body, HoneytokenFields.Body),
            ResponseNotesDto.Of(response?.Headers ?? [], response?.Body, texts)
        );
        return new RequestViewDto(
            request,
            country,
            favorite,
            response,
            headers,
            notes,
            await honeytokensService.GetFoundAsync(id, cancellationToken),
            await texts.GetHoneytokensAsync(cancellationToken)
        );
    }

    public Task<HoneytokensPageDto> GetHoneytokensAsync(HoneytokensQuery query, CancellationToken cancellationToken)
    {
        return honeytokensService.GetPageAsync(query, cancellationToken);
    }

    public Task<HoneytokenDto?> GetHoneytokenAsync(long id, CancellationToken cancellationToken)
    {
        return honeytokensService.GetAsync(id, cancellationToken);
    }

    public Task<ClientsPageDto> GetClientsAsync(ClientsQuery query, CancellationToken cancellationToken)
    {
        return clientsService.GetPageAsync(query, cancellationToken);
    }

    public Task<ClientDto?> GetClientAsync(string ip, CancellationToken cancellationToken)
    {
        return clientsService.GetAsync(ip, cancellationToken);
    }

    public Task<ClientAbuseDto?> GetClientAbuseAsync(string ip, CancellationToken cancellationToken)
    {
        return clientsService.GetAbuseAsync(ip, cancellationToken);
    }

    public Task<BlockedContactsPageDto> GetBlockedContactsAsync(
        BlockedContactsQuery query,
        CancellationToken cancellationToken
    )
    {
        return blockedContactsService.GetPageAsync(query, cancellationToken);
    }

    public Task<ReportsPageDto> GetReportsAsync(ReportsQuery query, CancellationToken cancellationToken)
    {
        return reportsService.GetPageAsync(query, cancellationToken);
    }

    public Task<ReportDetailsDto?> GetReportAsync(long id, CancellationToken cancellationToken)
    {
        return reportsService.GetAsync(id, cancellationToken);
    }

    public async Task<GeneratorsViewDto> GetGeneratorsAsync(CancellationToken cancellationToken)
    {
        var overview = await generatorsService.GetOverviewAsync(cancellationToken);
        return new GeneratorsViewDto(
            overview.Configured,
            overview.Generators,
            overview.Totals,
            overview.OldestQueuedAt,
            [.. overview.Generating.Select(ToRow)],
            [.. overview.Queued.Select(ToRow)],
            overview.TotalSlots,
            overview.BusySlots,
            overview.AsOf
        );
    }

    public Task<VersionsDto> GetVersionsAsync(CancellationToken cancellationToken)
    {
        return versionsService.GetAsync(cancellationToken);
    }

    public Task<SettingsDto> GetSettingsAsync(CancellationToken cancellationToken)
    {
        return settingsService.GetAsync(cancellationToken);
    }

    private static PagedDto<TRow> Rows<TItem, TRow>(PagedDto<TItem> page, Func<TItem, TRow> map)
    {
        return new PagedDto<TRow>([.. page.Items.Select(map)], page.Total, page.Page, page.PageSize);
    }

    private static EntryRowDto ToRow(Entry entry)
    {
        return new EntryRowDto(
            entry.Id,
            entry.State,
            entry.ForStatic,
            entry.Method,
            entry.Host,
            entry.Target,
            entry.ResponseStatus,
            entry.BodyLength,
            entry.Hits,
            entry.Attempts,
            entry.Generator,
            entry.Error,
            entry.CreatedAt,
            entry.ClaimedAt,
            entry.RequestedAt,
            entry.LastHitAt
        );
    }

    private static RequestRowDto ToRow(RequestRecord request, RequestHoneytokenDto[] honeytokens)
    {
        return new RequestRowDto(
            request.Id,
            request.ReceivedAt,
            request.ClientIp,
            request.Method,
            request.Host,
            request.Target,
            request.EntryId,
            request.Outcome,
            request.ResponseStatus,
            request.DurationMs,
            request.UserAgent,
            honeytokens
        );
    }
}
