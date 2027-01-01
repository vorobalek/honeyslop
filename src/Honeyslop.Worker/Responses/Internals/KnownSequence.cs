using System.Text.RegularExpressions;

namespace Honeyslop.Worker.Responses.Internals;

// Asked for something random, a small model counts: 1a2b3c4d5e6f, abc123def456, 9876543210.
internal static partial class KnownSequence
{
    private const int Interleaved = 6;
    private const int Triple = 3;

    // Letters and digits strictly in turn for that long are no chance, in order or not.
    private const int Alternating = 12;

    public static bool Has(string run)
    {
        if (IsAlphabet(run))
            return false;
        for (var start = 0; start + Interleaved <= run.Length; start++)
        {
            var window = run.AsSpan(start, Interleaved);
            if (IsInterleaved(window, 1) || IsInterleaved(window, -1) || IsTriples(window))
                return true;
        }

        return IsAlternating(run);
    }

    // Tables such as those of base64 and hex are code.
    public static bool IsAlphabet(string run)
    {
        return run.StartsWith("0123456789", StringComparison.Ordinal)
            || run.Contains("abcdefgh", StringComparison.OrdinalIgnoreCase);
    }

    public static bool IsCounted(string run)
    {
        return Has(run) || !IsAlphabet(run) && NumberRegex().IsMatch(run);
    }

    private static bool IsAlternating(string run)
    {
        var length = 1;
        for (var index = 1; index < run.Length && length < Alternating; index++)
            length = char.IsAsciiDigit(run[index]) == char.IsAsciiDigit(run[index - 1]) ? 1 : length + 1;
        return length >= Alternating;
    }

    // 1a2b3c or c3b2a1: letters and digits in turn, each kind in order.
    private static bool IsInterleaved(ReadOnlySpan<char> window, int step)
    {
        for (var index = 0; index < window.Length; index++)
            if (
                index > 0 && char.IsAsciiDigit(window[index]) == char.IsAsciiDigit(window[index - 1])
                || index > 1 && !Follows(window[index - 2], window[index], step)
            )
                return false;
        return true;
    }

    // abc123 or 789xyz.
    private static bool IsTriples(ReadOnlySpan<char> window)
    {
        var first = window[..Triple];
        var second = window[Triple..];
        return char.IsAsciiDigit(first[0]) != char.IsAsciiDigit(second[0]) && IsOrdered(first) && IsOrdered(second);
    }

    private static bool IsOrdered(ReadOnlySpan<char> triple)
    {
        var step = char.IsAsciiDigit(triple[0]) && triple[1] < triple[0] ? -1 : 1;
        return Follows(triple[0], triple[1], step) && Follows(triple[1], triple[2], step);
    }

    private static bool Follows(char previous, char next, int step)
    {
        if (char.IsAsciiDigit(previous) != char.IsAsciiDigit(next))
            return false;
        if (char.IsAsciiDigit(previous))
            return (previous - '0' + step + 10) % 10 == next - '0';
        var (from, to) = step > 0 ? (previous, next) : (next, previous);
        (from, to) = (char.ToLowerInvariant(from), char.ToLowerInvariant(to));
        return to == from + 1 || (to == 'a' && from is 'f' or 'z');
    }

    // Not 0123456789, a table of digits. Five to seven in order may be chance within a longer number: only on their own.
    [GeneratedRegex(
        "[0-9]*(?:(?<!0)12345678|98765432|87654321)[0-9]*|(?<![0-9])(?:12345(?:67?)?|98765(?:43?)?|(?:7?6)?54321)(?![0-9])",
        RegexOptions.CultureInvariant
    )]
    public static partial Regex NumberRegex();
}
