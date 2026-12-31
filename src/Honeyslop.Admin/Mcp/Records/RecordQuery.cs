using System.Text.Json.Nodes;

namespace Honeyslop.Admin.Mcp.Records;

public sealed record RecordQuery(
    string? Id = null,
    JsonObject? Filter = null,
    string? By = null,
    string? Sort = null,
    int Limit = RecordQuery.DefaultLimit,
    int Page = 0
)
{
    public const int DefaultLimit = 20;
    public const int MaxLimit = 100;

    public void EnsureNone()
    {
        string[] extra =
        [
            .. Id is not null ? ["id"] : Array.Empty<string>(),
            .. !string.IsNullOrWhiteSpace(By) ? ["by"] : Array.Empty<string>(),
            .. !string.IsNullOrWhiteSpace(Sort) ? ["sort"] : Array.Empty<string>(),
            .. Page > 0 ? ["page"] : Array.Empty<string>(),
        ];
        if (extra.Length > 0)
            throw new MalformedCallException(
                $"{string.Join(", ", extra)} cannot be used along with filter ids, which lists just those records."
            );
    }

    // An argument that would be ignored makes the answer look like something it is not. A limit never does.
    public void EnsureOnly(bool filter = false, bool by = false, bool sort = false, bool page = false)
    {
        string[] extra =
        [
            .. !filter && Filter is { Count: > 0 } ? ["filter"] : Array.Empty<string>(),
            .. !by && !string.IsNullOrWhiteSpace(By) ? ["by"] : Array.Empty<string>(),
            .. !sort && !string.IsNullOrWhiteSpace(Sort) ? ["sort"] : Array.Empty<string>(),
            .. !page && Page > 0 ? ["page"] : Array.Empty<string>(),
        ];
        if (extra.Length > 0)
            throw new MalformedCallException(
                $"{string.Join(", ", extra)} cannot be used here{(Id is not null ? " along with id" : by && !string.IsNullOrWhiteSpace(By) ? " along with by" : "")}."
            );
    }
}
