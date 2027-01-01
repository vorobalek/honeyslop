using System.Security.Cryptography;

namespace Honeyslop.Worker.Honeytokens;

internal static class HoneytokenValue
{
    // Without the characters that look alike.
    public const string Alphabet = "ABCDEFGHJKLMNPQRSTUVWXYZabcdefghijkmnopqrstuvwxyz23456789";

    // Always with a letter and a digit, so that it is neither a word nor a number.
    public static string Create(int minLength, int maxLength)
    {
        while (true)
        {
            var value = RandomNumberGenerator.GetString(
                Alphabet,
                RandomNumberGenerator.GetInt32(minLength, maxLength + 1)
            );
            if (value.Any(char.IsAsciiDigit) && value.Any(char.IsAsciiLetter))
                return value;
        }
    }
}
