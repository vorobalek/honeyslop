using System.Security.Cryptography;
using System.Text.RegularExpressions;

namespace Honeyslop.Worker.Responses.Internals.PlaceholderRules;

internal sealed partial class AwsKeyRule : IPlaceholderRule
{
    public string Fill(string text, FilledValues values)
    {
        text = AwsKeyIdRegex()
            .Replace(text, x => values.Once(x.Value, _ => x.Value[..4] + RandomText.Pick(RandomText.Base32, 16)));
        return AwsSecretRegex()
            .Replace(text, x =>
                values.Once(x.Value, _ => values.Secret(Convert.ToBase64String(RandomNumberGenerator.GetBytes(30))))
            );
    }

    // The two of the AWS documentation.
    [GeneratedRegex(@"\bA[KS]IA[A-Z0-9]*EXAMPLE[A-Z0-9]*", RegexOptions.CultureInvariant)]
    private static partial Regex AwsKeyIdRegex();

    [GeneratedRegex("wJalrXUtnFEMI[A-Za-z0-9/+]*", RegexOptions.CultureInvariant)]
    private static partial Regex AwsSecretRegex();
}
