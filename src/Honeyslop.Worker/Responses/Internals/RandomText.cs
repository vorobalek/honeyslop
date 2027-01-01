using Honeyslop.Worker.Honeytokens;

namespace Honeyslop.Worker.Responses.Internals;

internal static class RandomText
{
    public const string Digits = "0123456789";
    public const string Base32 = "ABCDEFGHIJKLMNOPQRSTUVWXYZ234567";
    public const string Hex = "0123456789abcdef";
    public const string Letters = "abcdefghijklmnopqrstuvwxyz";
    public const string Alphanumeric = HoneytokenValue.Alphabet;

    public static string Pick(string alphabet, int length)
    {
        return new string(Random.Shared.GetItems<char>(alphabet, length));
    }

    // A number does not start with a zero it did not have.
    public static string SameForm(string value)
    {
        var letters = value.All(x => x == '-' || char.IsAsciiHexDigit(x)) ? "abcdef" : Letters;
        return string.Concat(
            value.Select(
                (x, index) =>
                    char.IsAsciiDigit(x) ? Pick(index == 0 && x != '0' ? Digits[1..] : Digits, 1)
                    : char.IsAsciiLetterUpper(x) ? Pick(letters, 1).ToUpperInvariant()
                    : char.IsAsciiLetterLower(x) ? Pick(letters, 1)
                    : x.ToString()
            )
        );
    }
}
