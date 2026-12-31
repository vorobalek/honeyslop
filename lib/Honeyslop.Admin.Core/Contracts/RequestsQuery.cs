using Honeyslop.Admin.Core.Enums;
using Honeyslop.Admin.Core.Services;

namespace Honeyslop.Admin.Core.Contracts;

public sealed record RequestsQuery(
    RequestFilter Filter,
    Sorting<RequestColumn>? Sort = null,
    int Page = 0,
    int PageSize = IRequestsService.PageSize
);
