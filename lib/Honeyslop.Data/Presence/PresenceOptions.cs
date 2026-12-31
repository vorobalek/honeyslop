using Honeyslop.Data.Enums;

namespace Honeyslop.Data.Presence;

public sealed class PresenceOptions
{
    public static readonly TimeSpan ReportInterval = TimeSpan.FromSeconds(15);
    public static readonly TimeSpan Expiration = TimeSpan.FromMinutes(1);

    public string InstanceName { get; set; } = null!;
    public IReadOnlyDictionary<ComponentKind, string?> Commits { get; set; } = new Dictionary<ComponentKind, string?>();
}
