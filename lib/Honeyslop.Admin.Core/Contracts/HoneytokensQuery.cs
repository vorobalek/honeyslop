using Honeyslop.Admin.Core.Enums;
using Honeyslop.Admin.Core.Services;

namespace Honeyslop.Admin.Core.Contracts;

public sealed record HoneytokensQuery(
    string? Search = null,
    Sorting<HoneytokenColumn>? Sort = null,
    int Page = 0,
    int PageSize = IHoneytokensService.PageSize
);
