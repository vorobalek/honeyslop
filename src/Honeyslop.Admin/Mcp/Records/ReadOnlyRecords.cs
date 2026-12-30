using ModelContextProtocol;

namespace Honeyslop.Admin.Mcp.Records;

public abstract class ReadOnlyRecords : IRecords
{
    public abstract RecordKind Kind { get; }
    public abstract string ReadReference { get; }
    public string? WriteReference => null;

    public abstract Task<object> GetAsync(RecordQuery query, CancellationToken cancellationToken);

    public virtual Task<object> GetAsync(string[] ids, CancellationToken cancellationToken)
    {
        throw new MalformedCallException("There are no ids here: leave out the filter.");
    }

    public Task<object> SetAsync(RecordChange change, CancellationToken cancellationToken)
    {
        throw new McpException($"{Kind} are read only.");
    }
}
