using System.Text.Json.Serialization;

namespace Honeyslop.Admin.Mcp.Records;

public enum RecordKind
{
    [JsonStringEnumMemberName("entries")] Entries,
    [JsonStringEnumMemberName("clients")] Clients,
    [JsonStringEnumMemberName("requests")] Requests,
    [JsonStringEnumMemberName("reports")] Reports,
    [JsonStringEnumMemberName("contacts")] Contacts,
    [JsonStringEnumMemberName("settings")] Settings,
    [JsonStringEnumMemberName("generators")] Generators,
    [JsonStringEnumMemberName("versions")] Versions
}
