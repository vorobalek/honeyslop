using System.Text.RegularExpressions;

namespace Honeyslop.Worker.Responses.Internals.PlaceholderRules;

internal sealed partial class SequenceRule : IPlaceholderRule
{
    // A secret rather than a number or a name with one in it.
    private const int LongRun = 16;

    public string Fill(string text, FilledValues values)
    {
        return RunRegex()
            .Replace(text, x =>
                KnownSequence.Has(x.Value) || x.Length >= LongRun && KnownSequence.IsCounted(x.Value)
                    ? values.Once(x.Value, x.Length >= LongRun ? y => SameLength(y, values) : RandomText.SameForm)
                    : x.Value
            );
    }

    // Where the letters and the digits stand would give a long value away.
    private static string SameLength(string value, FilledValues values)
    {
        if (value.All(char.IsAsciiDigit))
            return RandomText.SameForm(value);
        var hex = value.All(char.IsAsciiHexDigit);
        var lower = hex ? RandomText.Hex : RandomText.Letters + RandomText.Digits;
        var upper = lower.ToUpperInvariant();
        var alphabet =
            !value.Any(char.IsAsciiLetterUpper) ? lower
            : value.Any(char.IsAsciiLetterLower) ? RandomText.Alphanumeric
            : upper;
        var filled = RandomText.Pick(alphabet, value.Length);
        return alphabet == RandomText.Alphanumeric ? values.Secret(filled) : filled;
    }

    [GeneratedRegex("[0-9a-z]{6,}", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)]
    private static partial Regex RunRegex();
}
