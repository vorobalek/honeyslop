using Honeyslop.Admin.Core.Services;

namespace Honeyslop.Admin.Mcp.Records;

public sealed class VersionRecords(IVersionsService versionsService) : ReadOnlyRecords
{
    internal const string About = "versions: every component with its replicas and their commits, read only";

    public override RecordKind Kind => RecordKind.Versions;
    public override string Reference => About;

    public override async Task<object> GetAsync(RecordQuery query, CancellationToken cancellationToken)
    {
        return await versionsService.GetAsync(cancellationToken);
    }
}
