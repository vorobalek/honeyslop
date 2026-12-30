using System.ComponentModel;
using System.Text.Json;
using System.Text.Json.Nodes;
using Honeyslop.Admin.Mcp.Records;
using ModelContextProtocol;
using ModelContextProtocol.Server;

namespace Honeyslop.Admin.Mcp;

// Two tools over every kind of record instead of a tool per action: the definitions stay in the context of a model for the
// whole conversation, so a new feature is a field of a record here and a few words in its reference, not another tool.
[McpServerToolType]
public sealed class RecordTools(IEnumerable<IRecords> records)
{
    private const string Reference =
        EntryRecords.About + "\n" +
        ClientRecords.About + "\n" +
        RequestRecords.About + "\n" +
        ReportRecords.About + "\n" +
        ContactRecords.About + "\n" +
        SettingRecords.About + "\n" +
        GeneratorRecords.About + "\n" +
        VersionRecords.About;

    [McpServerTool(Name = "get", Title = "Read honeyslop", ReadOnly = true, Idempotent = true, OpenWorld = true)]
    [Description("Read honeyslop, an LLM honeypot. Without id: a list of summaries, newest first.\n\n" + Reference)]
    public Task<string> GetAsync(
        RecordKind what,
        [Description("One record in full.")] JsonElement? id = null,
        JsonObject? filter = null,
        [Description("Count requests in groups.")]
        string? by = null,
        [Description("A column, \"-\" before it for descending.")]
        string? sort = null,
        [Description("Rows, at most 100.")] int limit = RecordQuery.DefaultLimit,
        [Description("From 0.")] int page = 0,
        CancellationToken cancellationToken = default)
    {
        var query = new RecordQuery(id is { } given ? Text(given) : null, filter, by, sort, Math.Clamp(limit, 1, RecordQuery.MaxLimit), Math.Max(0, page));
        return AnswerAsync(what, x => x.GetAsync(query, cancellationToken));
    }

    [McpServerTool(Name = "set", Title = "Change honeyslop", Destructive = true, Idempotent = false, OpenWorld = true)]
    [Description(
        "Change honeyslop: write the given values to the records with these ids or matching the filter ({\"all\": true} for every one) and keep the rest. null, not 0, goes back to the default or clears. Returns the records as they are now. get says what can be set.")]
    public Task<string> SetAsync(
        RecordKind what,
        JsonObject values,
        JsonElement[]? ids = null,
        JsonObject? filter = null,
        CancellationToken cancellationToken = default)
    {
        var change = new RecordChange([.. (ids ?? []).Select(Text).OfType<string>()], filter, values);
        return AnswerAsync(what, x => x.SetAsync(change, cancellationToken));
    }

    private async Task<string> AnswerAsync(RecordKind what, Func<IRecords, Task<object>> ask)
    {
        var asked = records.Single(x => x.Kind == what);
        try
        {
            return JsonSerializer.Serialize(await ask(asked), RecordJson.Options);
        }
        catch (MalformedCallException exception)
        {
            throw new McpException($"{exception.Message}\n\n{asked.Reference}");
        }
    }

    private static string? Text(JsonElement value)
    {
        return value.ValueKind == JsonValueKind.Null ? null : value.ToString();
    }
}
