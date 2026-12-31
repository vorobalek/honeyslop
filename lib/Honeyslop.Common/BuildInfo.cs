namespace Honeyslop.Common;

public static class BuildInfo
{
    public static readonly string? Commit = Normalize("HONEYSLOP_COMMIT".EnvironmentValue);

    public static string? Normalize(string? commit)
    {
        var trimmed = commit?.Trim();
        return trimmed is { Length: >= 7 and <= 64 } && trimmed.All(char.IsAsciiHexDigit)
            ? trimmed.ToLowerInvariant()
            : null;
    }
}
