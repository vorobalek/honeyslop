using System.Diagnostics.CodeAnalysis;
using System.Text.RegularExpressions;

namespace Honeyslop.Data.Requests;

public static class StaticFilePattern
{
    public const int MaxLength = 1024;

    // Scanners choose the text it runs on, so it must not backtrack.
    public static bool TryCompile(
        string pattern,
        [NotNullWhen(true)] out Regex? regex,
        [NotNullWhen(false)] out string? problem
    )
    {
        try
        {
            regex = new Regex(
                pattern,
                RegexOptions.NonBacktracking | RegexOptions.IgnoreCase | RegexOptions.CultureInvariant
            );
            problem = null;
            return true;
        }
        catch (ArgumentException exception)
        {
            problem = $"Not a regular expression: {exception.Message}";
        }
        catch (NotSupportedException)
        {
            problem = "Lookarounds, backreferences and atomic groups are not supported.";
        }

        regex = null;
        return false;
    }
}
