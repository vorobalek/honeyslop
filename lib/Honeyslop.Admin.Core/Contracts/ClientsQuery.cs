using Honeyslop.Admin.Core.Enums;
using Honeyslop.Admin.Core.Services;

namespace Honeyslop.Admin.Core.Contracts;

public sealed record ClientsQuery(
    int Days = 7,
    Sorting<ClientColumn>? Sort = null,
    int Page = 0,
    bool FavoritesOnly = false,
    int PageSize = IClientsService.PageSize
);
