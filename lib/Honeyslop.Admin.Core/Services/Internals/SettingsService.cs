using System.Text.RegularExpressions;
using Honeyslop.Admin.Core.Access;
using Honeyslop.Admin.Core.Contracts;
using Honeyslop.Admin.Core.Exceptions;
using Honeyslop.Admin.Core.Maintenance;
using Honeyslop.Admin.Core.Options;
using Honeyslop.Admin.Core.Text;
using Honeyslop.Data.Contracts;
using Honeyslop.Data.Entities;
using Honeyslop.Data.Enums;
using Honeyslop.Data.Repositories;
using Honeyslop.Data.Requests;
using Microsoft.Extensions.Options;

namespace Honeyslop.Admin.Core.Services.Internals;

internal sealed partial class SettingsService(
    ISettingsRepository settingsRepository,
    ICacheMaintenance cacheMaintenance,
    IPublicView publicView,
    IOptions<AbuseReportOptions> reportOptions,
    IOptions<UserAgentOptions> userAgentOptions,
    IOptions<ResponseDelayOptions> responseDelayOptions,
    IOptions<RequestRules> requestRules,
    IEntryRepository entryRepository,
    IAccessGuard access,
    IServerTimeRepository serverTime
) : ISettingsService
{
    public async Task<SettingsDto> GetAsync(CancellationToken cancellationToken)
    {
        await access.EnsureCanReadAsync(cancellationToken);
        var viewer = access.Viewer;
        var settings = await settingsRepository.GetAsync(viewer.UserId, cancellationToken);
        return new SettingsDto(
            settings.Honeyslop,
            userAgentOptions.Value.Default,
            responseDelayOptions.Value.DefaultMilliseconds,
            StaticFileExtensions.Format(requestRules.Value.StaticExtensions),
            requestRules.Value.StaticPattern,
            viewer.CanOperate ? reportOptions.Value.DefaultSenderName : null,
            settings.User?.SenderName
        );
    }

    public async Task<SettingsSaveDto> SaveAsync(HoneyslopSettings settings, CancellationToken cancellationToken)
    {
        access.EnsureCanOperate();
        settings = settings with
        {
            UserAgent = string.IsNullOrWhiteSpace(settings.UserAgent) ? null : settings.UserAgent.Trim(),
            StaticExtensions = CleanExtensions(settings.StaticExtensions),
            StaticPattern = string.IsNullOrWhiteSpace(settings.StaticPattern) ? null : settings.StaticPattern.Trim(),
        };
        var errors = Validate(settings);
        if (
            settings.StaticAnswer == StaticAnswer.Entry
            && await StaticEntryProblemAsync(settings.StaticEntryId, cancellationToken) is { } problem
        )
            errors[nameof(settings.StaticEntryId)] = problem;
        if (errors.Count > 0)
            return new SettingsSaveDto(errors, null);

        await settingsRepository.SaveAsync(
            settings,
            await serverTime.GetNowAsync(cancellationToken),
            cancellationToken
        );
        publicView.Reset();
        return new SettingsSaveDto(errors, await cacheMaintenance.RunAsync(settings, cancellationToken));
    }

    public async Task<string?> SavePersonalAsync(string? senderName, CancellationToken cancellationToken)
    {
        access.EnsureCanOperate();
        if (access.Viewer.UserId is not { } userId)
            throw new AccessDeniedException("Personal settings need a signed-in user.");
        var cleaned = SenderName.Clean(senderName);
        await settingsRepository.SaveAsync(
            new UserSettings { UserId = userId, SenderName = cleaned },
            await serverTime.GetNowAsync(cancellationToken),
            cancellationToken
        );
        return cleaned;
    }

    private string? CleanExtensions(string? text)
    {
        var extensions = StaticFileExtensions.Parse(text ?? string.Empty);
        return extensions.Count == 0 || extensions.SetEquals(requestRules.Value.StaticExtensions)
            ? null
            : StaticFileExtensions.Format(extensions);
    }

    private async Task<string?> StaticEntryProblemAsync(long? id, CancellationToken cancellationToken)
    {
        if (id is not { } chosen)
            return "Choose an entry.";
        return await entryRepository.GetByIdOrDefaultAsync(chosen, cancellationToken) is null
            ? $"Entry {chosen} does not exist."
            : null;
    }

    private static Dictionary<string, string> Validate(HoneyslopSettings settings)
    {
        var errors = new Dictionary<string, string>(StringComparer.Ordinal);
        if (settings.CacheTtl < TimeSpan.Zero)
            errors[nameof(settings.CacheTtl)] = "Must be zero or positive.";
        if (settings.KeepUnused < TimeSpan.Zero)
            errors[nameof(settings.KeepUnused)] = "Must be zero or positive.";
        if (settings.ClaimTimeout < TimeSpan.FromSeconds(20))
            errors[nameof(settings.ClaimTimeout)] = "Must be at least 20 seconds.";
        if (settings.RetryFailedAfter < TimeSpan.Zero)
            errors[nameof(settings.RetryFailedAfter)] = "Must be zero or positive.";
        if (settings.GenerationTimeLimit < TimeSpan.FromSeconds(10))
            errors[nameof(settings.GenerationTimeLimit)] = "Must be at least 10 seconds.";
        if (settings.GenerationWait < TimeSpan.Zero)
            errors[nameof(settings.GenerationWait)] = "Must be zero or positive.";
        if (settings.RequestRetention < TimeSpan.Zero)
            errors[nameof(settings.RequestRetention)] = "Must be zero or positive.";
        if (settings.ResponseDelayMilliseconds is < 0 or > Entry.ResponseDelayMaxMilliseconds)
            errors[nameof(settings.ResponseDelayMilliseconds)] =
                $"Must be from 0 to {Entry.ResponseDelayMaxMilliseconds} milliseconds.";
        if (
            settings.AutoDelayMinMilliseconds < 0
            || settings.AutoDelayMinMilliseconds >= settings.AutoDelayMaxMilliseconds
        )
            errors[nameof(settings.AutoDelayMinMilliseconds)] = "Must be zero or more and below the maximum.";
        if (settings.AutoDelayMaxMilliseconds > Entry.ResponseDelayMaxMilliseconds)
            errors[nameof(settings.AutoDelayMaxMilliseconds)] =
                $"Must be at most {Entry.ResponseDelayMaxMilliseconds} milliseconds.";
        if (
            settings.AutoHoneytokenMinLength < Honeytoken.ValueMinLength
            || settings.AutoHoneytokenMinLength > settings.AutoHoneytokenMaxLength
        )
            errors[nameof(settings.AutoHoneytokenMinLength)] =
                $"Must be at least {Honeytoken.ValueMinLength} and at most the longest length.";
        if (settings.AutoHoneytokenMaxLength > Honeytoken.AutoValueMaxLength)
            errors[nameof(settings.AutoHoneytokenMaxLength)] =
                $"Must be at most {Honeytoken.AutoValueMaxLength} characters.";
        if (settings.UserAgent is not null && !UserAgentHeader.IsValid(settings.UserAgent))
            errors[nameof(settings.UserAgent)] = "Must be a valid User-Agent header of at most 512 characters.";
        if (settings.StaticExtensions?.Length > StaticFileExtensions.MaxLength)
            errors[nameof(settings.StaticExtensions)] = $"Must be at most {StaticFileExtensions.MaxLength} characters.";
        else if (
            settings.StaticExtensions is not null
            && StaticFileExtensions.Parse(settings.StaticExtensions).FirstOrDefault(x => !Extension().IsMatch(x))
                is { } wrong
        )
            errors[nameof(settings.StaticExtensions)] = $"\"{wrong}\" is not an extension, separate them with commas.";
        if (settings.StaticPattern?.Length > StaticFilePattern.MaxLength)
            errors[nameof(settings.StaticPattern)] = $"Must be at most {StaticFilePattern.MaxLength} characters.";
        else if (
            settings.StaticPattern is not null
            && !StaticFilePattern.TryCompile(settings.StaticPattern, out _, out var problem)
        )
            errors[nameof(settings.StaticPattern)] = problem;
        if (!Enum.IsDefined(settings.StaticAnswer))
            errors[nameof(settings.StaticAnswer)] = "Must be a status, an entry or noise.";
        if (settings.StaticStatus is < 200 or > 599)
            errors[nameof(settings.StaticStatus)] = "Must be from 200 to 599.";
        if (!Enum.IsDefined(settings.StaticNoise))
            errors[nameof(settings.StaticNoise)] = "Must be tier 1, 2 or 3.";
        return errors;
    }

    // The last dot starts the extension, so it cannot hold another one.
    [GeneratedRegex("^[^\\s./?#]+$")]
    private static partial Regex Extension();
}
