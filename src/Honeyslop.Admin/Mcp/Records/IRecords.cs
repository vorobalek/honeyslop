namespace Honeyslop.Admin.Mcp.Records;

public interface IRecords
{
    RecordKind Kind { get; }

    // What can be filtered and set. The tools carry it in their description and every malformed call gets it back.
    string Reference { get; }

    Task<object> GetAsync(RecordQuery query, CancellationToken cancellationToken);
    Task<object> SetAsync(RecordChange change, CancellationToken cancellationToken);
}
