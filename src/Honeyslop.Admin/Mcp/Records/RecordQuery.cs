using System.Text.Json.Nodes;

namespace Honeyslop.Admin.Mcp.Records;

public sealed record RecordQuery(
    string? Id = null,
    JsonObject? Filter = null,
    string? By = null,
    string? Sort = null,
    int Limit = RecordQuery.DefaultLimit,
    int Page = 0)
{
    public const int DefaultLimit = 20;
    public const int MaxLimit = 100;
}
