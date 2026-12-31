using Honeyslop.Admin.Core.Enums;
using Honeyslop.Admin.Core.Services;

namespace Honeyslop.Admin.Core.Contracts;

public sealed record EntriesQuery(
    EntryFilter Filter,
    Sorting<EntryColumn>? Sort = null,
    int Page = 0,
    int PageSize = IEntriesService.PageSize
);
