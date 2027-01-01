using System.Text.RegularExpressions;

namespace Honeyslop.Worker.Profiling;

internal static class Patterns
{
    public static Regex Path(string pattern)
    {
        return new Regex(pattern, RegexOptions.IgnoreCase | RegexOptions.CultureInvariant | RegexOptions.Compiled);
    }
}
