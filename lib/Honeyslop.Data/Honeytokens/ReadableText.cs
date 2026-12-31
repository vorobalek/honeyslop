using System.Text;
using System.Text.RegularExpressions;
using System.Text.Unicode;

namespace Honeyslop.Data.Honeytokens;

// A text as it is and with whatever is encoded in it decoded, one inside another included: percent-encoding, JSON escapes,
// Base64 and the parts of a JWT.
public sealed partial class ReadableText(string? text)
{
    private const int MaxDepth = 3;
    private const int MaxDecodedLength = 1 << 19;
    private const int MaxListed = 20;
    private const int Around = 200;

    private readonly Lazy<TextReading[]> _readings = new(() => Read(text ?? string.Empty));

    // What a person would rather read decoded.
    public DecodedText[] Decoded =>
        [
            .. _readings
                .Value.Where(IsWorthReading)
                .DistinctBy(x => x.Text)
                .Take(MaxListed)
                .Select(x => new DecodedText(x)),
        ];

    public static string Normalize(string value)
    {
        return value.Replace("\r\n", "\n");
    }

    public bool Has(string value, StringComparison comparison = StringComparison.Ordinal)
    {
        return _readings.Value.Any(x => x.Text.Contains(value, comparison));
    }

    public TextMatch[] Find(string value, StringComparison comparison = StringComparison.Ordinal)
    {
        var matches = new List<TextMatch>();
        foreach (var reading in _readings.Value)
            for (
                var index = reading.Text.IndexOf(value, comparison);
                index >= 0;
                index = reading.Text.IndexOf(value, index + value.Length, comparison)
            )
            {
                var (from, to) = reading.Locate(index, value.Length);
                matches.Add(
                    new TextMatch(
                        from,
                        to,
                        reading.Encodings,
                        reading.IsFragment ? Cut(reading.Text, index, value.Length) : null
                    )
                );
            }

        return [.. matches.DistinctBy(x => (x.From, x.To))];
    }

    // A page with an escape somewhere in it is readable as it is.
    private static bool IsWorthReading(TextReading reading)
    {
        return !reading.IsGuess
            && reading.Encodings switch
            {
                [.., TextEncodingKind.Base64 or TextEncodingKind.Jwt] => true,
                [.., TextEncodingKind.Url] => !reading.Text.Contains('<'),
                [.., TextEncodingKind.Json] => reading.Text.AsSpan().TrimStart() is ['{' or '[', ..],
                _ => false,
            };
    }

    private static string Cut(string text, int index, int length)
    {
        var from = Math.Max(0, index - Around);
        var to = Math.Min(text.Length, index + length + Around);
        return $"{(from > 0 ? "…" : string.Empty)}{text[from..to]}{(to < text.Length ? "…" : string.Empty)}";
    }

    private static TextReading[] Read(string text)
    {
        var readings = new List<TextReading> { TextReading.Of(text) };
        var seen = new HashSet<string>(StringComparer.Ordinal) { readings[0].Text };
        var decodedLength = 0;
        // Those added on the way are read too, an encoding deeper.
        for (var index = 0; index < readings.Count; index++)
        {
            if (readings[index].Encodings.Length == MaxDepth)
                continue;
            foreach (var decoded in Unwrap(readings[index]))
            {
                if (!seen.Add(decoded.Text))
                    continue;
                decodedLength += decoded.Text.Length;
                if (decodedLength > MaxDecodedLength)
                    return [.. readings];
                readings.Add(decoded);
            }
        }

        return [.. readings];
    }

    private static IEnumerable<TextReading> Unwrap(TextReading reading)
    {
        if (reading.DecodeUrl(false) is { } url)
            yield return url;
        if (reading.Text.Contains('+') && reading.DecodeUrl(true) is { } form)
            yield return form;
        if (reading.DecodeJson() is { } json)
            yield return json;
        var tokens = JwtRegex().Matches(reading.Text);
        foreach (
            var run in BasicRegex()
                .Matches(reading.Text)
                .Concat(Base64Regex().Matches(reading.Text))
                .Concat(Base64UrlRegex().Matches(reading.Text))
                .Select(x => x.Groups["encoded"])
        )
            if (DecodeBase64(run.Value) is { } decoded)
                yield return reading.Decode(
                    decoded,
                    run.Index,
                    run.Length,
                    tokens.Any(x => x.Index <= run.Index && run.Index + run.Length <= x.Index + x.Length)
                        ? TextEncodingKind.Jwt
                        : TextEncodingKind.Base64
                );
    }

    // Null unless it is a text: most of what looks like Base64 is not.
    private static string? DecodeBase64(string encoded)
    {
        var digits = encoded.TrimEnd('=').Replace('-', '+').Replace('_', '/');
        if (digits.Length % 4 == 1)
            return null;
        var bytes = new byte[digits.Length];
        if (!Convert.TryFromBase64String(digits.PadRight((digits.Length + 3) / 4 * 4, '='), bytes, out var length))
            return null;
        var decoded = bytes.AsSpan(0, length);
        if (!Utf8.IsValid(decoded))
            return null;
        var text = Encoding.UTF8.GetString(decoded);
        return text.Any(x => char.IsControl(x) && x is not ('\t' or '\r' or '\n')) ? null : text;
    }

    [GeneratedRegex(
        @"\bBasic\s+(?<encoded>[A-Za-z0-9+/]{2,}={0,2})",
        RegexOptions.IgnoreCase | RegexOptions.CultureInvariant
    )]
    private static partial Regex BasicRegex();

    // Shorter ones are too often words that happen to decode.
    [GeneratedRegex("(?<encoded>[A-Za-z0-9+/]{12,}={0,2})", RegexOptions.CultureInvariant)]
    private static partial Regex Base64Regex();

    [GeneratedRegex("(?<encoded>[A-Za-z0-9_-]{12,}={0,2})", RegexOptions.CultureInvariant)]
    private static partial Regex Base64UrlRegex();

    [GeneratedRegex(@"eyJ[A-Za-z0-9_-]+\.[A-Za-z0-9_-]+(?:\.[A-Za-z0-9_-]*)?", RegexOptions.CultureInvariant)]
    private static partial Regex JwtRegex();
}
