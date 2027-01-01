using System.Security.Claims;
using Honeyslop.Admin.Access;
using Honeyslop.Admin.Configuration;
using Honeyslop.Admin.Core.Contracts;
using Honeyslop.Admin.Core.Services;
using Honeyslop.Admin.Live;
using Honeyslop.Admin.Live.Contracts;
using Honeyslop.Admin.Live.Contracts.Watches;
using Honeyslop.Admin.Live.Enums;
using Honeyslop.Admin.Views;
using Honeyslop.Admin.Views.Contracts;
using Honeyslop.Data.Enums;
using Microsoft.AspNetCore.SignalR;

namespace Honeyslop.Admin.Hubs;

public sealed class AdminHub(
    ILiveSubscriptions subscriptions,
    IWatchHandlers watches,
    IEntriesService entriesService,
    IRequestsService requestsService,
    IHoneytokensService honeytokensService,
    IClientsService clientsService,
    ISettingsService settingsService,
    IBlockedContactsService blockedContactsService,
    StaticFilesCommit webCommit
) : Hub
{
    private ClaimsPrincipal User => Context.User ?? new ClaimsPrincipal();

    private string Audience => User.CanOperate ? "operators" : "anonymous";

    private string PersonalAudience => User.CanOperate ? $"operator {User.UserId}" : "anonymous";

    [HubMethodName("session")]
    public SessionDto GetSession()
    {
        return new SessionDto(
            AppConfiguration.SignInEnabled,
            User.Identity?.IsAuthenticated == true,
            User.DisplayName,
            User.UserId,
            User.CanOperate,
            webCommit.Value
        );
    }

    [HubMethodName("watch")]
    public Task WatchAsync(string watch, WatchRequest request)
    {
        var handler = watches.For(request);
        var audience = handler.Audience == WatchAudience.Personal ? PersonalAudience : Audience;
        return subscriptions.WatchAsync(
            new LiveWatch(
                Context.ConnectionId,
                watch,
                audience,
                request,
                User,
                handler.InterestIn(request),
                (views, cancellationToken) => handler.BuildAsync(views, request, cancellationToken)
            ),
            Context.ConnectionAborted
        );
    }

    [HubMethodName("unwatch")]
    public Task UnwatchAsync(string watch)
    {
        return subscriptions.UnwatchAsync(Context.ConnectionId, watch, Context.ConnectionAborted);
    }

    [HubMethodName("expireEntries")]
    public Task<int> ExpireEntriesAsync(long[] ids)
    {
        return entriesService.ExpireAsync(ids, Context.ConnectionAborted);
    }

    [HubMethodName("expireMatching")]
    public Task<int> ExpireMatchingAsync(EntryFilter filter)
    {
        return entriesService.ExpireMatchingAsync(filter, Context.ConnectionAborted);
    }

    [HubMethodName("regenerateEntries")]
    public Task<EntryChangeDto> RegenerateEntriesAsync(long[] ids, string? guidance)
    {
        return entriesService.RegenerateAsync(ids, guidance, default, Context.ConnectionAborted);
    }

    [HubMethodName("regenerateWithHoneytoken")]
    public Task<EntryChangeDto> RegenerateWithHoneytokenAsync(long id)
    {
        return entriesService.RegenerateWithHoneytokenAsync(id, Context.ConnectionAborted);
    }

    [HubMethodName("replaceEntries")]
    public Task<EntryChangeDto> ReplaceEntriesAsync(long[] ids, EntryResponseDto response)
    {
        return entriesService.ReplaceAsync(ids, response, default, Context.ConnectionAborted);
    }

    [HubMethodName("createEntry")]
    public Task<EntryChangeDto> CreateEntryAsync(EntryRequestDto request, string? guidance)
    {
        return entriesService.CreateAsync(request, guidance, default, Context.ConnectionAborted);
    }

    [HubMethodName("createEntryWithResponse")]
    public Task<EntryChangeDto> CreateEntryWithResponseAsync(EntryAddressDto address, EntryResponseDto response)
    {
        return entriesService.CreateWithResponseAsync(address, response, default, Context.ConnectionAborted);
    }

    [HubMethodName("createStaticEntry")]
    public Task<EntryChangeDto> CreateStaticEntryAsync(string? guidance)
    {
        return entriesService.CreateForStaticAsync(guidance, default, Context.ConnectionAborted);
    }

    [HubMethodName("createStaticEntryWithResponse")]
    public Task<EntryChangeDto> CreateStaticEntryWithResponseAsync(EntryResponseDto response)
    {
        return entriesService.CreateForStaticWithResponseAsync(response, default, Context.ConnectionAborted);
    }

    [HubMethodName("deleteRequests")]
    public Task<int> DeleteRequestsAsync(long[] ids)
    {
        return requestsService.DeleteAsync(ids, Context.ConnectionAborted);
    }

    [HubMethodName("createHoneytoken")]
    public Task<HoneytokenChangeDto> CreateHoneytokenAsync(string? value, HoneytokenFields[]? fields)
    {
        return honeytokensService.CreateAsync(value, fields, Context.ConnectionAborted);
    }

    [HubMethodName("setHoneytokenFields")]
    public Task<HoneytokenChangeDto> SetHoneytokenFieldsAsync(long id, HoneytokenFields[] fields)
    {
        return honeytokensService.SetFieldsAsync([id], fields, Context.ConnectionAborted);
    }

    [HubMethodName("deleteHoneytokens")]
    public Task<int> DeleteHoneytokensAsync(long[] ids)
    {
        return honeytokensService.DeleteAsync(ids, Context.ConnectionAborted);
    }

    [HubMethodName("setClientDelay")]
    public Task<ClientChangeDto> SetClientDelayAsync(string ip, int? milliseconds)
    {
        return clientsService.SetAsync(ip, ServingChange.Delay(milliseconds), null, Context.ConnectionAborted);
    }

    [HubMethodName("setClientNoise")]
    public Task<ClientChangeDto> SetClientNoiseAsync(string ip, NoiseTier? tier)
    {
        return clientsService.SetAsync(ip, ServingChange.WithNoise(tier), null, Context.ConnectionAborted);
    }

    [HubMethodName("setClientFavorite")]
    public Task<ClientChangeDto> SetClientFavoriteAsync(string ip, bool favorite)
    {
        return clientsService.SetAsync(ip, default, favorite, Context.ConnectionAborted);
    }

    [HubMethodName("relearnDelays")]
    public Task<ClientDelaysChangeDto> RelearnDelaysAsync()
    {
        return clientsService.RelearnDelaysAsync(Context.ConnectionAborted);
    }

    [HubMethodName("resetClientDelays")]
    public Task<ClientDelaysChangeDto> ResetClientDelaysAsync()
    {
        return clientsService.ResetResponseDelaysAsync(Context.ConnectionAborted);
    }

    [HubMethodName("setEntryDelay")]
    public Task<EntryChangeDto> SetEntryDelayAsync(long[] ids, int? milliseconds)
    {
        return entriesService.SetServingAsync(ids, ServingChange.Delay(milliseconds), Context.ConnectionAborted);
    }

    [HubMethodName("setEntryNoise")]
    public Task<EntryChangeDto> SetEntryNoiseAsync(long[] ids, NoiseTier? tier)
    {
        return entriesService.SetServingAsync(ids, ServingChange.WithNoise(tier), Context.ConnectionAborted);
    }

    [HubMethodName("report")]
    public Task<ReportRequestDto> ReportAsync(string ip, string? senderName)
    {
        return clientsService.ReportAsync(ip, senderName, Context.ConnectionAborted);
    }

    [HubMethodName("blockContacts")]
    public Task<ContactsChangeDto> BlockContactsAsync(string[] contacts, string? note)
    {
        return blockedContactsService.BlockAsync(contacts, note, Context.ConnectionAborted);
    }

    [HubMethodName("unblockContacts")]
    public Task<ContactsChangeDto> UnblockContactsAsync(string[] contacts)
    {
        return blockedContactsService.UnblockAsync(contacts, Context.ConnectionAborted);
    }

    [HubMethodName("saveSettings")]
    public async Task<SettingsSaveDto> SaveSettingsAsync(SettingsFormDto form)
    {
        var current = (await settingsService.GetAsync(Context.ConnectionAborted)).Settings;
        return await settingsService.SaveAsync(
            current with
            {
                CacheTtl = TimeSpan.FromSeconds(form.CacheTtlSeconds),
                KeepUnused = TimeSpan.FromSeconds(form.KeepUnusedSeconds),
                GenerationEnabled = form.GenerationEnabled,
                RequestRetention = TimeSpan.FromSeconds(form.RequestRetentionSeconds),
                GenerationWait = TimeSpan.FromSeconds(form.GenerationWaitSeconds),
                AllowRefusals = form.AllowRefusals,
                ClaimTimeout = TimeSpan.FromSeconds(form.ClaimTimeoutSeconds),
                RetryFailedAfter = TimeSpan.FromSeconds(form.RetryFailedSeconds),
                GenerationTimeLimit = TimeSpan.FromSeconds(form.GenerationTimeLimitSeconds),
                PublicView = form.PublicView,
                UserAgent = string.IsNullOrWhiteSpace(form.UserAgent) ? null : form.UserAgent.Trim(),
                ResponseDelayMilliseconds = form.ResponseDelayMilliseconds,
                AutoDelayEnabled = form.AutoDelayEnabled,
                AutoDelayMinMilliseconds = form.AutoDelayMinMilliseconds,
                AutoDelayMaxMilliseconds = form.AutoDelayMaxMilliseconds,
                NoiseEnabled = form.NoiseEnabled,
                AutoHoneytokensEnabled = form.AutoHoneytokensEnabled,
                AutoHoneytokenMinLength = form.AutoHoneytokenMinLength,
                AutoHoneytokenMaxLength = form.AutoHoneytokenMaxLength,
                StaticExtensions = form.StaticExtensions,
                StaticPattern = form.StaticPattern,
                StaticAnswer = form.StaticAnswer,
                StaticStatus = form.StaticStatus,
                StaticEntryId = form.StaticEntryId,
                StaticNoise = form.StaticNoise,
            },
            Context.ConnectionAborted
        );
    }

    [HubMethodName("savePersonal")]
    public Task<string?> SavePersonalAsync(string? senderName)
    {
        return settingsService.SavePersonalAsync(senderName, Context.ConnectionAborted);
    }

    public override Task OnDisconnectedAsync(Exception? exception)
    {
        subscriptions.Drop(Context.ConnectionId);
        return base.OnDisconnectedAsync(exception);
    }
}
