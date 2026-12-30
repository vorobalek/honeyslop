using ModelContextProtocol;

namespace Honeyslop.Admin.Mcp.Records;

public abstract class ReadOnlyRecords : IRecords
{
    public abstract RecordKind Kind { get; }
    public abstract string Reference { get; }

    public abstract Task<object> GetAsync(RecordQuery query, CancellationToken cancellationToken);

    public Task<object> SetAsync(RecordChange change, CancellationToken cancellationToken)
    {
        throw new McpException($"{Kind} are read only.");
    }
}
