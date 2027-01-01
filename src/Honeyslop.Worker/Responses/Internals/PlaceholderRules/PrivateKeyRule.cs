using System.Text.RegularExpressions;

namespace Honeyslop.Worker.Responses.Internals.PlaceholderRules;

internal sealed partial class PrivateKeyRule : IPlaceholderRule
{
    public string Fill(string text, FilledValues values)
    {
        return PrivateKeyRegex()
            .Replace(text, x => values.IsSent(x.Value) ? x.Value : values.Filled(x.Value, PrivateKey));
    }

    private static string PrivateKey(string block)
    {
        var pem = PrivateKeyPem.Create(PrivateKeyRegex().Match(block).Groups["label"].Value);
        return block.Contains('\n') ? pem : pem.Replace("\n", "\\n", StringComparison.Ordinal);
    }

    [GeneratedRegex(
        @"-----BEGIN (?<label>(?:(?:RSA|OPENSSH|EC) )?PRIVATE KEY)-----.*?-----END \k<label>-----",
        RegexOptions.Singleline | RegexOptions.CultureInvariant
    )]
    private static partial Regex PrivateKeyRegex();
}
