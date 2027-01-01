using System.Text.RegularExpressions;

namespace Honeyslop.Worker.Responses.Internals.PlaceholderRules;

internal sealed partial class ConnectionPasswordRule : IPlaceholderRule
{
    public string Fill(string text, FilledValues values)
    {
        return ConnectionPasswordRegex()
            .Replace(text, x => values.Once(x.Value, _ => values.Secret(RandomText.Pick(RandomText.Alphanumeric, 16))));
    }

    [GeneratedRegex(
        @"(?<=://[^\s:/@""']+:)" + Placeholders.Weak + "[0-9]{0,4}(?=@)",
        RegexOptions.IgnoreCase | RegexOptions.CultureInvariant
    )]
    private static partial Regex ConnectionPasswordRegex();
}
