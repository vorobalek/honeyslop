using Honeyslop.Admin.Core.Services;

namespace Honeyslop.Admin.Mcp.Records;

public sealed class VersionRecords(IVersionsService versionsService) : ReadOnlyRecords
{
    internal const string Readable = "versions: every component with its replicas and their commits";

    public override RecordKind Kind => RecordKind.Versions;
    public override string ReadReference => Readable;

    public override async Task<object> GetAsync(RecordQuery query, CancellationToken cancellationToken)
    {
        query.EnsureOnly();
        return await versionsService.GetAsync(cancellationToken);
    }
}
