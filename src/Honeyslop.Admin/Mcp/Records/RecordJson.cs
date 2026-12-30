using System.Text.Encodings.Web;
using System.Text.Json;
using System.Text.Json.Nodes;
using System.Text.Json.Serialization;
using ModelContextProtocol;

namespace Honeyslop.Admin.Mcp.Records;

internal static class RecordJson
{
    public static JsonSerializerOptions Options { get; } = new(JsonSerializerDefaults.Web)
    {
        DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull,
        Encoder = JavaScriptEncoder.UnsafeRelaxedJsonEscaping,
        UnmappedMemberHandling = JsonUnmappedMemberHandling.Disallow,
        Converters =
        {
            new JsonStringEnumConverter(null, false),
            new UtcConverter()
        }
    };

    public static T Read<T>(JsonObject? json, string what)
        where T : new()
    {
        if (json is null)
            return new T();
        try
        {
            return json.Deserialize<T>(Options) ?? new T();
        }
        catch (JsonException exception)
        {
            var name = exception.Path is { Length: > 2 } path ? path[2..] : null;
            throw new MalformedCallException(name is null ? $"The {what} cannot be read." : $"The {what} cannot take {name}: there is no such name or the value is wrong.");
        }
    }

    public static T ReadEnum<T>(string value, string what)
        where T : struct, Enum
    {
        return Enum.TryParse<T>(value, true, out var parsed) && Enum.IsDefined(parsed) && !char.IsDigit(value[0])
            ? parsed
            : throw new MalformedCallException($"{what} is one of {string.Join(", ", Enum.GetNames<T>().Select(JsonNamingPolicy.CamelCase.ConvertName))}.");
    }

    public static long ReadId(string id)
    {
        return long.TryParse(id, out var value) ? value : throw new MalformedCallException($"The id {id} is not a number.");
    }

    public static string Name<T>(T value)
        where T : struct, Enum
    {
        return JsonNamingPolicy.CamelCase.ConvertName(value.ToString());
    }

    // Models give a body or headers as text or as the JSON they stand for.
    public static string? Text(JsonNode? node)
    {
        return node is JsonValue value && value.TryGetValue<string>(out var text) ? text : node?.ToJsonString(Options);
    }

    public static void EnsureDone(IReadOnlyDictionary<string, string> errors, string? done = null)
    {
        if (errors.Count == 0)
            return;
        var problems = string.Join(' ', errors.Select(x => $"{x.Key}: {x.Value}"));
        throw new McpException(done is null ? problems : $"{done} The rest was not: {problems}");
    }
}
