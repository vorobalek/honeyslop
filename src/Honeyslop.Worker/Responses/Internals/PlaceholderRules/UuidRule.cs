using System.Text.RegularExpressions;

namespace Honeyslop.Worker.Responses.Internals.PlaceholderRules;

internal sealed partial class UuidRule : IPlaceholderRule
{
    public string Fill(string text, FilledValues values)
    {
        return UuidRegex()
            .Replace(text, x =>
                KnownSequence.IsCounted(x.Value.Replace("-", string.Empty, StringComparison.Ordinal))
                    ? values.Once(x.Value, Uuid)
                    : x.Value
            );
    }

    // The letters past f, which no UUID has, go too.
    private static string Uuid(string value)
    {
        var uuid = Guid.NewGuid().ToString();
        return value.Any(char.IsAsciiLetterUpper) ? uuid.ToUpperInvariant() : uuid;
    }

    [GeneratedRegex(
        @"(?<![0-9a-z])[0-9a-z]{8}(?:-[0-9a-z]{4}){3}-[0-9a-z]{12}(?![0-9a-z])",
        RegexOptions.IgnoreCase | RegexOptions.CultureInvariant
    )]
    private static partial Regex UuidRegex();
}
