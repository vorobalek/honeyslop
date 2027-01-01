using System.Text.RegularExpressions;

namespace Honeyslop.Worker.Responses.Internals.PlaceholderRules;

internal sealed partial class NamedSecretRule : IPlaceholderRule
{
    public string Fill(string text, FilledValues values)
    {
        return NamedSecretRegex()
            .Replace(text, x =>
                x.Groups["before"].Value
                + values.Once(x.Groups["name"].Value + "=" + x.Groups["value"].Value, _ =>
                    values.Secret(
                        RandomText.Pick(
                            RandomText.Alphanumeric,
                            PasswordRegex().IsMatch(x.Groups["name"].Value) ? 16 : 32
                        )
                    )
                )
            );
    }

    [GeneratedRegex(@"(?:password|passwd|pass|pwd)$", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)]
    private static partial Regex PasswordRegex();

    [GeneratedRegex(
        @"(?<before>(?<name>[a-z0-9_.-]*(?:password|passwd|pass|pwd|key|token|secret|salt))[""']?\s*[=:]\s*[""']?)(?<value>"
            + Placeholders.Blank
            + "|"
            + Placeholders.Weak
            + "[0-9]{1,4}(?![0-9a-z]))",
        RegexOptions.IgnoreCase | RegexOptions.CultureInvariant
    )]
    private static partial Regex NamedSecretRegex();
}
