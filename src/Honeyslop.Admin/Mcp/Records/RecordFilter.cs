using System.Text.Json;
using System.Text.Json.Nodes;

namespace Honeyslop.Admin.Mcp.Records;

internal static class RecordFilter
{
    // Ids name the records outright, so with another condition beside them it is unclear which of the two was meant.
    public static (string[]? Ids, JsonObject? Others) Split(JsonObject? filter)
    {
        if (filter?["ids"] is not { } ids)
            return (null, Without(filter));
        if (filter.Any(x => x.Key != "ids" && x.Value is not null))
            throw new MalformedCallException("ids cannot be combined with other filters.");
        if (
            ids is not JsonArray list
            || list.Any(x =>
                x is not JsonValue value || value.GetValueKind() is not (JsonValueKind.String or JsonValueKind.Number)
            )
        )
            throw new MalformedCallException("ids is a list of ids.");
        return list.Count > 0
            ? ([.. list.Select(x => x!.ToString().Trim()).Distinct()], null)
            : throw new MalformedCallException("ids is empty: it names no record.");
    }

    // Some clients fill in every name they know.
    private static JsonObject? Without(JsonObject? filter)
    {
        if (filter?.ContainsKey("ids") != true)
            return filter;
        var rest = filter.DeepClone().AsObject();
        rest.Remove("ids");
        return rest;
    }
}
