using System.Text.Json.Nodes;

namespace Honeyslop.Admin.Mcp.Records;

public sealed record RecordChange(string[] Ids,
    JsonObject? Filter,
    JsonObject Values);
