using System.Text.RegularExpressions;
using Honeyslop.Admin.Core.Access;
using Honeyslop.Admin.Core.Clients;
using Honeyslop.Admin.Core.Contracts;
using Honeyslop.Admin.Core.Exceptions;
using Honeyslop.Admin.Core.Extensions;
using Honeyslop.Admin.Core.Options;
using Honeyslop.Common;
using Honeyslop.Data.Contracts;
using Honeyslop.Data.Entities;
using Honeyslop.Data.Enums;
using Honeyslop.Data.Repositories;
using Honeyslop.Data.Requests;
using Honeyslop.Data.Responses;
using Honeyslop.Llm.Contracts;
using Microsoft.Extensions.Options;

namespace Honeyslop.Admin.Core.Services.Internals;

internal sealed partial class EntriesService(
    IEntryRepository entryRepository,
    IGenerationOutputStore outputStore,
    IClientFavoriteRepository clientFavoriteRepository,
    ICountryLookup countryLookup,
    IAccessGuard access,
    IServerTimeRepository serverTime,
    ISettingsRepository settingsRepository,
    IOptions<RequestRules> requestRules,
    IOptions<ResponseDelayOptions> responseDelayOptions
) : IEntriesService
{
    private const string GuidanceRequired = "Required for static files, the model knows nothing else about them.";

    public async Task<EntriesPageDto> GetPageAsync(EntriesQuery query, CancellationToken cancellationToken)
    {
        await access.EnsureCanReadAsync(cancellationToken);
        if (query.Filter.Origin is not null && !access.Viewer.CanOperate)
            throw new AccessDeniedException("Sign in to see who wrote the responses.");
        var page = Math.Max(0, query.Page);
        var asOf = await serverTime.GetNowAsync(cancellationToken);
        var (host, target, state, origin, honeytokenId) = query.Filter;
        var (order, direction) = query.Sort.ToOrder();
        var totals = await entryRepository.GetTotalsAsync(cancellationToken);
        var total = await entryRepository.CountAsync(host, target, state, origin, honeytokenId, cancellationToken);
        var entries = await entryRepository.GetPageAsync(
            host,
            target,
            state,
            origin,
            honeytokenId,
            order,
            direction,
            page,
            query.PageSize,
            cancellationToken
        );
        return new EntriesPageDto(totals, new PagedDto<Entry>(entries, total, page, query.PageSize), asOf);
    }

    public async Task<EntryDetailsDto?> GetAsync(long id, CancellationToken cancellationToken)
    {
        await access.EnsureCanReadAsync(cancellationToken);
        var entry = await entryRepository.GetByIdOrDefaultAsync(id, cancellationToken);
        if (entry is null)
            return null;
        if (!access.Viewer.CanOperate)
        {
            entry.ChangedBy = null;
            entry.Guidance = null;
            entry.Origin = EntryOrigin.Unknown;
        }

        var current =
            entry.Status == EntryStatus.Expired
                ? await entryRepository.GetByKeyHashOrDefaultAsync(entry.KeyHash, cancellationToken)
                : null;
        var settings = (await settingsRepository.GetAsync(null, cancellationToken)).Honeyslop;
        return new EntryDetailsDto(
            entry,
            entry.ClientIp is null ? null : countryLookup.Find(entry.ClientIp),
            entry.ClientIp is not null && await clientFavoriteRepository.AnyAsync(entry.ClientIp, cancellationToken),
            current?.Id,
            entry.State == EntryState.Generating ? outputStore.GetOrDefault(entry.Id) : null,
            settings.ResponseDelayMilliseconds ?? responseDelayOptions.Value.DefaultMilliseconds,
            settings.NoiseEnabled,
            settings.AutoHoneytokensEnabled && IsByModel(entry),
            await serverTime.GetNowAsync(cancellationToken)
        );
    }

    public async Task<GenerationOutputDto?> GetOutputAsync(long id, CancellationToken cancellationToken)
    {
        await access.EnsureCanReadAsync(cancellationToken);
        return outputStore.GetOrDefault(id);
    }

    public async Task<string?> GetPreviewAsync(long id, CancellationToken cancellationToken)
    {
        await access.EnsureCanReadAsync(cancellationToken);
        return (await entryRepository.GetByIdOrDefaultAsync(id, cancellationToken))?.ResponseBody;
    }

    public async Task<int> ExpireAsync(IReadOnlyCollection<long> ids, CancellationToken cancellationToken)
    {
        access.EnsureCanOperate();
        return ids.Count > 0
            ? await entryRepository.ExpireAsync(ids, await serverTime.GetNowAsync(cancellationToken), cancellationToken)
            : 0;
    }

    public async Task<int> ExpireMatchingAsync(EntryFilter filter, CancellationToken cancellationToken)
    {
        access.EnsureCanOperate();
        return await entryRepository.ExpireMatchingAsync(
            filter.Host,
            filter.Target,
            filter.State,
            filter.Origin,
            filter.HoneytokenId,
            await serverTime.GetNowAsync(cancellationToken),
            cancellationToken
        );
    }

    public async Task<EntryChangeDto> RegenerateAsync(
        IReadOnlyCollection<long> ids,
        string? guidance,
        ServingChange serving,
        CancellationToken cancellationToken
    )
    {
        access.EnsureCanOperate();
        var errors = new Dictionary<string, string>();
        var note = ReadGuidance(guidance, errors);
        await serving.CheckAsync(errors, settingsRepository, cancellationToken);
        return errors.Count > 0
            ? new EntryChangeDto(errors, [])
            : await ReplaceWithAsync(
                ids,
                note is not null,
                (current, now) => Queued(current, note, serving, now),
                cancellationToken
            );
    }

    public async Task<EntryChangeDto> RegenerateWithHoneytokenAsync(long id, CancellationToken cancellationToken)
    {
        access.EnsureCanOperate();
        if (!(await settingsRepository.GetAsync(null, cancellationToken)).Honeyslop.AutoHoneytokensEnabled)
            return Refused("Entries", "Auto-Honeytokens are off, turn them on in the settings first.");
        if (await entryRepository.GetByIdOrDefaultAsync(id, cancellationToken) is not { } entry || !IsByModel(entry))
            return Refused("Entries", "Only a response the model wrote, still served, can be generated again.");
        return await ReplaceWithAsync(
            [id],
            true,
            (current, now) => Queued(current, current.Guidance, default, now),
            cancellationToken
        );
    }

    public async Task<EntryChangeDto> ReplaceAsync(
        IReadOnlyCollection<long> ids,
        EntryResponseDto response,
        ServingChange serving,
        CancellationToken cancellationToken
    )
    {
        access.EnsureCanOperate();
        var errors = Validate(response);
        await serving.CheckAsync(errors, settingsRepository, cancellationToken);
        return errors.Count > 0
            ? new EntryChangeDto(errors, [])
            : await ReplaceWithAsync(
                ids,
                true,
                (current, now) => Written(current, response, serving, now),
                cancellationToken
            );
    }

    public async Task<EntryChangeDto> CreateAsync(
        EntryRequestDto request,
        string? guidance,
        ServingChange serving,
        CancellationToken cancellationToken
    )
    {
        access.EnsureCanOperate();
        var errors = new Dictionary<string, string>();
        var template = await ReadRequestAsync(request, errors, cancellationToken);
        var note = ReadGuidance(guidance, errors);
        await serving.CheckAsync(errors, settingsRepository, cancellationToken);
        return template is null || errors.Count > 0
            ? new EntryChangeDto(errors, [])
            : await CreateWithAsync(template, (current, now) => Queued(current, note, serving, now), cancellationToken);
    }

    public async Task<EntryChangeDto> CreateWithResponseAsync(
        EntryAddressDto address,
        EntryResponseDto response,
        ServingChange serving,
        CancellationToken cancellationToken
    )
    {
        access.EnsureCanOperate();
        var errors = Validate(response);
        var template = await ReadRequestAsync(
            new EntryRequestDto(address.Method, address.Host, address.Target, null, null),
            errors,
            cancellationToken
        );
        await serving.CheckAsync(errors, settingsRepository, cancellationToken);
        return template is null || errors.Count > 0
            ? new EntryChangeDto(errors, [])
            : await CreateWithAsync(
                template,
                (current, now) => Written(current, response, serving, now),
                cancellationToken
            );
    }

    public async Task<EntryChangeDto> CreateForStaticAsync(
        string? guidance,
        ServingChange serving,
        CancellationToken cancellationToken
    )
    {
        access.EnsureCanOperate();
        var errors = new Dictionary<string, string>();
        var note = ReadGuidance(guidance, errors);
        if (note is null)
            errors[nameof(Entry.Guidance)] = GuidanceRequired;
        await serving.CheckAsync(errors, settingsRepository, cancellationToken);
        return errors.Count > 0
            ? new EntryChangeDto(errors, [])
            : await CreateWithAsync(
                ForStatic(),
                (current, now) => Queued(current, note, serving, now),
                cancellationToken
            );
    }

    public async Task<EntryChangeDto> CreateForStaticWithResponseAsync(
        EntryResponseDto response,
        ServingChange serving,
        CancellationToken cancellationToken
    )
    {
        access.EnsureCanOperate();
        var errors = Validate(response);
        await serving.CheckAsync(errors, settingsRepository, cancellationToken);
        return errors.Count > 0
            ? new EntryChangeDto(errors, [])
            : await CreateWithAsync(
                ForStatic(),
                (current, now) => Written(current, response, serving, now),
                cancellationToken
            );
    }

    public async Task<EntryChangeDto> SetServingAsync(
        IReadOnlyCollection<long> ids,
        ServingChange serving,
        CancellationToken cancellationToken
    )
    {
        access.EnsureCanOperate();
        var errors = new Dictionary<string, string>();
        await serving.CheckAsync(errors, settingsRepository, cancellationToken);
        if (errors.Count > 0)
            return new EntryChangeDto(errors, []);
        var changed =
            ids.Count > 0
                ? await entryRepository.SetServingAsync(
                    ids,
                    serving.DelayMilliseconds,
                    serving.Noise,
                    await serverTime.GetNowAsync(cancellationToken),
                    cancellationToken
                )
                : [];
        return changed.Length > 0
            ? new EntryChangeDto(errors, changed)
            : Refused("Entries", "None of these entries is served any more.");
    }

    // Older entries do not say who wrote them, only which model if one did.
    private static bool IsByModel(Entry entry)
    {
        return entry.Status == EntryStatus.Ready && entry.Model is not null;
    }

    private static string? ReadGuidance(string? guidance, Dictionary<string, string> errors)
    {
        var note = string.IsNullOrWhiteSpace(guidance) ? null : guidance.Trim();
        if (note?.Length > Entry.GuidanceMaxLength)
            errors[nameof(Entry.Guidance)] = $"Must be at most {Entry.GuidanceMaxLength} characters.";
        return note;
    }

    private static Entry ForStatic()
    {
        return new Entry { KeyHash = EntryKey.ForStatic().Hash, ForStatic = true };
    }

    private async Task<EntryChangeDto> CreateWithAsync(
        Entry template,
        Func<Entry, DateTimeOffset, Entry> create,
        CancellationToken cancellationToken
    )
    {
        var entry = create(template, await serverTime.GetNowAsync(cancellationToken));
        if (await entryRepository.TryAddAsync(entry, cancellationToken))
            return new EntryChangeDto(new Dictionary<string, string>(), [entry.Id]);
        var existing = await entryRepository.GetByKeyHashOrDefaultAsync(template.KeyHash, cancellationToken);
        return existing is null
            ? Refused("Entries", "Another change to this request got there first, try again.")
            : new EntryChangeDto(
                new Dictionary<string, string>
                {
                    ["Entries"] = $"This request already has entry {existing.Id}, change that one instead.",
                },
                [existing.Id]
            );
    }

    private async Task<Entry?> ReadRequestAsync(
        EntryRequestDto request,
        Dictionary<string, string> errors,
        CancellationToken cancellationToken
    )
    {
        var method = RequestRules.NormalizeMethod(request.Method.Trim());
        if (method is null)
            errors[nameof(request.Method)] = "Must be GET, HEAD, POST, PUT, PATCH or DELETE.";

        var host = request.Host.Trim().ToLowerInvariant();
        if (host.Length == 0)
            errors[nameof(request.Host)] = "Required.";
        else if (host.Length > Entry.HostMaxLength || !HostName().IsMatch(host))
            errors[nameof(request.Host)] = "A host name or address, without a scheme, port or path.";

        var target = request.Target.Trim();
        var settings = (await settingsRepository.GetAsync(null, cancellationToken)).Honeyslop;
        if (TargetProblem(method, target, settings) is { } targetProblem)
            errors[nameof(request.Target)] = targetProblem;

        var headers = RequestHeaders(request.Headers, out var headersProblem);
        if (headersProblem is not null)
            errors["RequestHeaders"] = headersProblem;

        var body = string.IsNullOrEmpty(request.Body) ? null : request.Body;
        if (body?.Length > Entry.RequestBodyMaxLength)
            errors["RequestBody"] = $"Must be at most {Entry.RequestBodyMaxLength} characters.";

        if (method is null || errors.Count > 0)
            return null;
        return new Entry
        {
            KeyHash = RequestKey.Create(method, host, target).Hash,
            Method = method,
            Host = host,
            Target = target,
            UserAgent = UserAgentOf(headers),
            RequestHeaders = headers,
            RequestBody = body,
        };
    }

    private string? TargetProblem(string? method, string target, HoneyslopSettings settings)
    {
        if (target.Length == 0)
            return "Required.";
        if (target.Any(x => char.IsWhiteSpace(x) || char.IsControl(x)))
            return "Must not contain spaces or control characters, encode them as %20 and the like.";
        if (method is null)
            return null;
        return requestRules.Value.Classify(method, target, settings).Kind switch
        {
            ClassificationKind.BadRequest => "Must start with /.",
            ClassificationKind.UriTooLong => $"Must be at most {requestRules.Value.MaxTargetLength} characters.",
            ClassificationKind.StaticFile =>
                "The settings treat this path as a static file, so the entry would never be served.",
            _ => null,
        };
    }

    private static string? RequestHeaders(string? text, out string? problem)
    {
        problem = null;
        var lines = (text ?? string.Empty).Split('\n').Select(x => x.Trim()).Where(x => x.Length > 0).ToArray();
        foreach (var line in lines)
        {
            var colon = line.IndexOf(':');
            if (colon < 1 || !ResponseHeaderRules.IsName(line[..colon].Trim()))
            {
                problem = $"Write each header as Name: value, \"{line}\" is not.";
                return null;
            }
        }

        var headers = string.Concat(lines.Select(x => x + "\n"));
        if (headers.Length > Entry.RequestHeadersMaxLength)
            problem = $"Must be at most {Entry.RequestHeadersMaxLength} characters.";
        return headers.Length > 0 ? headers : null;
    }

    private static string? UserAgentOf(string? headers)
    {
        var line = headers
            ?.Split('\n')
            .FirstOrDefault(x => x.StartsWith("User-Agent:", StringComparison.OrdinalIgnoreCase));
        return line?["User-Agent:".Length..]?.Trim().Truncate(Entry.UserAgentMaxLength);
    }

    private async Task<EntryChangeDto> ReplaceWithAsync(
        IReadOnlyCollection<long> ids,
        bool includeStatic,
        Func<Entry, DateTimeOffset, Entry> replace,
        CancellationToken cancellationToken
    )
    {
        var changeable = ids.Count > 0 ? await entryRepository.GetChangeableAsync(ids, cancellationToken) : [];
        if (changeable.Length == 0)
            return Refused("Entries", "Each of these paths already has a newer entry, change that one instead.");
        if (!includeStatic)
            changeable = [.. changeable.Where(x => !x.ForStatic)];
        if (changeable.Length == 0)
            return Refused(nameof(Entry.Guidance), GuidanceRequired);
        var now = await serverTime.GetNowAsync(cancellationToken);
        Entry[] replacements =
        [
            .. changeable
                .GroupBy(x => Convert.ToHexString(x.KeyHash))
                .Select(x =>
                    x.OrderBy(entry => entry.Status == EntryStatus.Expired).ThenByDescending(entry => entry.Id).First()
                )
                .Select(x => replace(x, now)),
        ];
        if (!await entryRepository.TryReplaceAsync(replacements, now, cancellationToken))
            return Refused("Entries", "Another change to these entries got there first, reload them and try again.");
        return new EntryChangeDto(new Dictionary<string, string>(), [.. replacements.Select(x => x.Id)]);
    }

    private Entry Queued(Entry current, string? guidance, ServingChange serving, DateTimeOffset now)
    {
        var entry = Copy(current, serving, now);
        entry.Status = EntryStatus.Pending;
        entry.Guidance = guidance;
        return entry;
    }

    private Entry Written(Entry current, EntryResponseDto response, ServingChange serving, DateTimeOffset now)
    {
        var entry = Copy(current, serving, now);
        entry.Status = EntryStatus.Ready;
        entry.ResponseStatus = response.Status;
        entry.ResponseHeaders =
        [
            .. WithContentType(response.Headers).Select(x => new ResponseHeader { Name = x.Name, Value = x.Value }),
        ];
        entry.ResponseBody = response.Body;
        entry.Origin = EntryOrigin.Written;
        entry.GeneratedAt = now;
        return entry;
    }

    private Entry Copy(Entry current, ServingChange serving, DateTimeOffset now)
    {
        return new Entry
        {
            KeyHash = current.KeyHash,
            ForStatic = current.ForStatic,
            Method = current.Method,
            Host = current.Host,
            Target = current.Target,
            ClientIp = current.ClientIp,
            UserAgent = current.UserAgent,
            RequestHeaders = current.RequestHeaders,
            RequestBody = current.RequestBody,
            ResponseDelayMilliseconds = serving.DelayMilliseconds.Or(current.ResponseDelayMilliseconds),
            Noise = serving.Noise.Or(current.Noise),
            ChangedBy = access.Viewer.Name,
            CreatedAt = now,
            UpdatedAt = now,
        };
    }

    private static Dictionary<string, string> Validate(EntryResponseDto response)
    {
        var errors = new Dictionary<string, string>();
        if (response.Status is < 200 or > 599)
            errors[nameof(response.Status)] = "Must be from 200 to 599.";
        if (HeaderProblem(response.Headers) is { } problem)
            errors[nameof(response.Headers)] = problem;
        if (response.Body.Length > Entry.ResponseBodyMaxLength)
            errors[nameof(response.Body)] = $"Must be at most {Entry.ResponseBodyMaxLength} characters.";
        return errors;
    }

    private static string? HeaderProblem(IReadOnlyCollection<ResponseHeader> headers)
    {
        if (headers.Count > Entry.ResponseHeadersMaxCount)
            return $"At most {Entry.ResponseHeadersMaxCount} headers.";
        foreach (var header in headers)
        {
            if (!ResponseHeaderRules.IsName(header.Name))
                return $"\"{header.Name}\" is not a header name.";
            if (ResponseHeaderRules.IsSetByServer(header.Name))
                return $"{header.Name} is set by the server.";
            if (!ResponseHeaderRules.IsValue(header.Value))
                return $"The value of {header.Name} must be printable ASCII and at most {ResponseHeader.ValueMaxLength} characters.";
        }

        return null;
    }

    private static IReadOnlyList<ResponseHeader> WithContentType(ResponseHeader[] headers)
    {
        return headers.Any(x => x.Name.Equals(ResponseHeaderRules.ContentType, StringComparison.OrdinalIgnoreCase))
            ? headers
            :
            [
                .. headers,
                new ResponseHeader
                {
                    Name = ResponseHeaderRules.ContentType,
                    Value = ResponseHeaderRules.DefaultContentType,
                },
            ];
    }

    private static EntryChangeDto Refused(string field, string error)
    {
        return new EntryChangeDto(new Dictionary<string, string> { [field] = error }, []);
    }

    [GeneratedRegex(@"^(\[[0-9a-f:.]+\]|[a-z0-9]([a-z0-9._-]*[a-z0-9])?)$")]
    private static partial Regex HostName();
}
