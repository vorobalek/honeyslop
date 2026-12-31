using Honeyslop.Admin.Core.Enums;
using Honeyslop.Admin.Core.Services;

namespace Honeyslop.Admin.Core.Contracts;

public sealed record ReportsQuery(
    Sorting<ReportColumn>? Sort = null,
    int Page = 0,
    int PageSize = IReportsService.PageSize
);
