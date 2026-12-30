using System.Net;
using Honeyslop.Admin.Core.Contracts;
using Honeyslop.Admin.Core.Enums;
using Honeyslop.Admin.Core.Services;
using ModelContextProtocol;

namespace Honeyslop.Admin.Mcp.Records;

public sealed class ReportRecords(IReportsService reportsService, IClientsService clientsService) : IRecords
{
    internal const string About =
        """
        reports: abuse reports. With an IP as id: the network, its abuse contacts and the letter a new report would carry
         set on IPs: send true mails a report for good, senderName
        """;

    private static readonly Dictionary<string, ReportColumn> Columns = new(StringComparer.OrdinalIgnoreCase)
    {
        ["created"] = ReportColumn.Requested,
        ["client"] = ReportColumn.Client,
        ["to"] = ReportColumn.To,
        ["state"] = ReportColumn.Status,
        ["attempts"] = ReportColumn.Attempts,
        ["error"] = ReportColumn.Error,
        ["by"] = ReportColumn.By,
        ["sent"] = ReportColumn.Sent,
        ["requests"] = ReportColumn.Requests
    };

    public RecordKind Kind => RecordKind.Reports;
    public string Reference => About;

    public async Task<object> GetAsync(RecordQuery query, CancellationToken cancellationToken)
    {
        if (query.Id is { } id)
        {
            if (!long.TryParse(id, out var report) && IPAddress.TryParse(id, out _))
                return await clientsService.GetAbuseAsync(id, cancellationToken) ?? throw new McpException($"{id} never sent anything.");
            report = RecordJson.ReadId(id);
            return await reportsService.GetAsync(report, cancellationToken) ?? throw new McpException($"There is no report {report}.");
        }

        if (query.Filter is { Count: > 0 })
            throw new MalformedCallException("Reports have no filter: give a report or an IP as id.");
        var page = await reportsService.GetPageAsync(new ReportsQuery(RecordTable.Sort(query.Sort, Columns), query.Page, query.Limit), cancellationToken);
        return RecordTable.From(page.Reports, x => new Dictionary<string, object?>
        {
            ["id"] = x.Id,
            ["created"] = RecordTable.Time(x.CreatedAt),
            ["client"] = x.ClientIp,
            ["to"] = string.Join(", ", x.Recipients),
            ["state"] = x.State,
            ["attempts"] = x.Attempts,
            ["error"] = x.Error,
            ["by"] = x.RequestedBy,
            ["sent"] = RecordTable.Time(x.SentAt),
            ["retry"] = RecordTable.Time(x.RetryAt),
            ["requests"] = x.AttachedRequests
        });
    }

    public async Task<object> SetAsync(RecordChange change, CancellationToken cancellationToken)
    {
        var values = RecordJson.Read<Values>(change.Values, "values");
        if (change.Ids.Length == 0 || change.Filter is not null || !values.Send)
            throw new MalformedCallException("Give the IPs to report as ids, and send true.");
        var outcomes = new List<object>();
        foreach (var ip in change.Ids.Distinct())
        {
            var report = await clientsService.ReportAsync(ip, values.SenderName, cancellationToken);
            outcomes.Add(new
            {
                Client = ip,
                report.Outcome,
                report.ReportId
            });
        }

        return outcomes;
    }

    internal sealed record Values
    {
        public bool Send { get; init; }
        public string? SenderName { get; init; }
    }
}
