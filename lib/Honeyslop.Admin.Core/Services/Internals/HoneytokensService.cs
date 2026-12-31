using Honeyslop.Admin.Core.Access;
using Honeyslop.Admin.Core.Contracts;
using Honeyslop.Admin.Core.Extensions;
using Honeyslop.Data.Contracts;
using Honeyslop.Data.Entities;
using Honeyslop.Data.Enums;
using Honeyslop.Data.Honeytokens;
using Honeyslop.Data.Repositories;

namespace Honeyslop.Admin.Core.Services.Internals;

internal sealed class HoneytokensService(
    IHoneytokenRepository repository,
    IAccessGuard access,
    IServerTimeRepository serverTime
) : IHoneytokensService
{
    public async Task<HoneytokensPageDto> GetPageAsync(HoneytokensQuery query, CancellationToken cancellationToken)
    {
        await access.EnsureCanReadAsync(cancellationToken);
        var page = Math.Max(0, query.Page);
        var (order, direction) = query.Sort.ToOrder();
        var found = await repository.GetPageAsync(
            query.Search,
            order,
            direction,
            page,
            query.PageSize,
            cancellationToken
        );
        var total = await repository.CountAsync(query.Search, cancellationToken);
        return new HoneytokensPageDto(
            new PagedDto<HoneytokenDto>([.. found.Select(Show)], total, page, query.PageSize),
            await serverTime.GetNowAsync(cancellationToken)
        );
    }

    public async Task<HoneytokenDto?> GetAsync(long id, CancellationToken cancellationToken)
    {
        return (await LoadAsync([id], cancellationToken)).SingleOrDefault();
    }

    public async Task<HoneytokenMatchDto[]> GetFoundAsync(long requestId, CancellationToken cancellationToken)
    {
        await access.EnsureCanReadAsync(cancellationToken);
        var found = (await repository.GetFoundAsync([requestId], cancellationToken)).ToDictionary(
            x => x.HoneytokenId,
            x => x.Found
        );
        return
        [
            .. (await LoadAsync(found.Keys, cancellationToken)).Select(x => new HoneytokenMatchDto(
                x,
                found[x.Id].Split()
            )),
        ];
    }

    public async Task<INotedTexts> NoteTextsAsync(long? requestId, long? entryId, CancellationToken cancellationToken)
    {
        await access.EnsureCanReadAsync(cancellationToken);
        return new NotedTexts(
            requestId is { } request ? await repository.GetPossibleInRequestAsync(request, cancellationToken) : [],
            entryId is { } entry ? await repository.GetPossibleInEntryAsync(entry, cancellationToken) : [],
            LoadAsync
        );
    }

    public async Task<HoneytokenChangeDto> CreateAsync(
        string? value,
        HoneytokenFields[]? fields,
        CancellationToken cancellationToken
    )
    {
        access.EnsureCanOperate();
        var clean = ReadableText.Normalize(value ?? string.Empty).Trim();
        if (clean.Length is < Honeytoken.ValueMinLength or > Honeytoken.ValueMaxLength)
            return Refused(
                nameof(Honeytoken.Value),
                $"Must be {Honeytoken.ValueMinLength} to {Honeytoken.ValueMaxLength} characters."
            );
        if (clean.Contains('\0'))
            return Refused(nameof(Honeytoken.Value), "Must not have a null character.");
        var asked = fields is null ? HoneytokenFields.All : Join(fields);
        if (Problem(asked) is { } problem)
            return Refused(nameof(Honeytoken.Fields), problem);

        var honeytoken = new Honeytoken
        {
            Value = clean,
            Fields = asked,
            CreatedBy = access.Viewer.Name,
            CreatedAt = await serverTime.GetNowAsync(cancellationToken),
            SearchBelowId = Honeytoken.NothingSearched,
            SearchEntriesBelowId = Honeytoken.NothingSearched,
        };
        if (await repository.TryAddAsync(honeytoken, cancellationToken))
            return new HoneytokenChangeDto(new Dictionary<string, string>(), [honeytoken.Id]);
        var existing = await repository.GetByValueOrDefaultAsync(clean, cancellationToken);
        return Refused(nameof(Honeytoken.Value), $"It is honeytoken {existing?.Id} already.");
    }

    public async Task<HoneytokenChangeDto> SetFieldsAsync(
        IReadOnlyCollection<long> ids,
        HoneytokenFields[] fields,
        CancellationToken cancellationToken
    )
    {
        access.EnsureCanOperate();
        var asked = Join(fields);
        return Problem(asked) is { } problem
            ? Refused(nameof(Honeytoken.Fields), problem)
            : new HoneytokenChangeDto(
                new Dictionary<string, string>(),
                await repository.SetFieldsAsync(ids, asked, cancellationToken)
            );
    }

    public Task<int> DeleteAsync(IReadOnlyCollection<long> ids, CancellationToken cancellationToken)
    {
        access.EnsureCanOperate();
        return repository.DeleteAsync(ids, cancellationToken);
    }

    private async Task<HoneytokenDto[]> LoadAsync(IReadOnlyCollection<long> ids, CancellationToken cancellationToken)
    {
        await access.EnsureCanReadAsync(cancellationToken);
        return ids.Count == 0 ? [] : [.. (await repository.GetActivityAsync(ids, cancellationToken)).Select(Show)];
    }

    private HoneytokenDto Show(HoneytokenActivity activity)
    {
        var honeytoken = activity.Honeytoken;
        return new HoneytokenDto(
            honeytoken.Id,
            honeytoken.Value,
            honeytoken.Fields.Split(),
            access.Viewer.CanOperate ? honeytoken.CreatedBy : null,
            honeytoken.CreatedAt,
            honeytoken.SearchBelowId is not null,
            activity.Requests,
            activity.LastSeenAt
        );
    }

    private static HoneytokenFields Join(HoneytokenFields[] fields)
    {
        return fields.Aggregate(HoneytokenFields.None, (x, y) => x | y);
    }

    private static string? Problem(HoneytokenFields fields)
    {
        return fields == HoneytokenFields.None || (fields & ~HoneytokenFields.All) != 0
            ? $"Choose at least one of {string.Join(", ", HoneytokenFieldsExtensions.Every)}."
            : null;
    }

    private static HoneytokenChangeDto Refused(string field, string error)
    {
        return new HoneytokenChangeDto(new Dictionary<string, string> { [field] = error }, []);
    }
}
