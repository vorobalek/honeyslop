using System.Text.RegularExpressions;

namespace Honeyslop.Worker.Responses.Internals.PlaceholderRules;

internal sealed partial class MacAddressRule : IPlaceholderRule
{
    public string Fill(string text, FilledValues values)
    {
        return KnownMacRegex().Replace(text, x => values.Once(x.Value, Mac));
    }

    private static string Mac(string value)
    {
        // Most of 00:00:xx to 00:25:xx belongs to real vendors.
        var octets = Enumerable
            .Range(0, 4)
            .Select(_ => RandomText.Pick(RandomText.Hex, 2))
            .Prepend($"{Random.Shared.Next(0x26):x2}")
            .Prepend("00");
        var mac = string.Join(value[2], octets);
        return value.Any(char.IsAsciiLetterUpper) || !value.Any(char.IsAsciiLetter) ? mac.ToUpperInvariant() : mac;
    }

    [GeneratedRegex(
        @"\b(?:00[:-]11[:-]22[:-]33[:-]44[:-]55|aa[:-]bb[:-]cc[:-]dd[:-]ee[:-]ff)\b",
        RegexOptions.IgnoreCase | RegexOptions.CultureInvariant
    )]
    private static partial Regex KnownMacRegex();
}
