namespace Honeyslop.Admin.Mcp.Records;

public interface IRecords
{
    RecordKind Kind { get; }

    // What can be read and set. The tools carry them in their descriptions and every malformed call gets its one back.
    string ReadReference { get; }
    string? WriteReference { get; }

    Task<object> GetAsync(RecordQuery query, CancellationToken cancellationToken);

    // The summaries of exactly these records, whatever a list leaves out or puts on another page.
    Task<object> GetAsync(string[] ids, CancellationToken cancellationToken);
    Task<object> SetAsync(RecordChange change, CancellationToken cancellationToken);
}
