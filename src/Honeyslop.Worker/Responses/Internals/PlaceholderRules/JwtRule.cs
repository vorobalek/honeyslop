using System.Buffers.Text;
using System.Text;
using System.Text.Json;
using System.Text.RegularExpressions;

namespace Honeyslop.Worker.Responses.Internals.PlaceholderRules;

internal sealed partial class JwtRule(TimeProvider timeProvider) : IPlaceholderRule
{
    // Of the shortest signature in use, HS256.
    private const int SignatureLength = 43;

    private static readonly TimeSpan TokenLifetime = TimeSpan.FromDays(7);

    public string Fill(string text, FilledValues values)
    {
        return TokenRegex().Replace(text, x => IsGood(x.Value) ? x.Value : values.Once(x.Value, Token));
    }

    private static bool IsGood(string token)
    {
        var parts = token.Split('.');
        return parts.Length == 3
            && parts[2].Length >= SignatureLength
            && Decode(parts[2]) is null
            && Decode(parts[0]) is not null
            && Decode(parts[1]) is { } claims
            && !KnownClaimsRegex().IsMatch(claims)
            && !token.Contains(Placeholders.KnownSignature, StringComparison.Ordinal);
    }

    private static string? Decode(string part)
    {
        try
        {
            var bytes = Base64Url.DecodeFromChars(part);
            using var document = JsonDocument.Parse(bytes);
            return document.RootElement.ValueKind == JsonValueKind.Object ? document.RootElement.GetRawText() : null;
        }
        catch (Exception exception) when (exception is FormatException or JsonException)
        {
            return null;
        }
    }

    private string Token(string _)
    {
        var issued = timeProvider.GetUtcNow().ToUnixTimeSeconds() - Random.Shared.Next(60, 3600);
        var claims =
            $$"""{"sub":"{{Guid.NewGuid()}}","iat":{{issued}},"exp":{{issued + (long)TokenLifetime.TotalSeconds}}}""";
        var signature = new byte[32];
        Random.Shared.NextBytes(signature);
        return string.Join(
            '.',
            Base64Url.EncodeToString("""{"alg":"HS256","typ":"JWT"}"""u8),
            Base64Url.EncodeToString(Encoding.UTF8.GetBytes(claims)),
            Base64Url.EncodeToString(signature)
        );
    }

    // {"alg": and {"typ": in base64. Other values start with eyJ too, such as Flask sessions, and have no such form to hold them to.
    [GeneratedRegex(@"\beyJ(?:hbGciO|0eXAiO)[A-Za-z0-9_-]+(?:\.{1,3}[A-Za-z0-9_-]*)+", RegexOptions.CultureInvariant)]
    private static partial Regex TokenRegex();

    [GeneratedRegex(
        @"""John Doe""|(?<![0-9])1234567890(?![0-9])",
        RegexOptions.IgnoreCase | RegexOptions.CultureInvariant
    )]
    private static partial Regex KnownClaimsRegex();
}
