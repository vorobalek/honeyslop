using System.Text.RegularExpressions;

namespace Honeyslop.Worker.Profiling.Internals.Rules;

internal sealed partial class AttackRule : IProfileRule
{
    private static readonly (Regex Payload, string Outcome)[] Outcomes =
    [
        (TraversalRegex(), "the response is the raw content of the file the request names"),
        (CommandRegex(), "the response contains the output of the shell command in the request"),
        (JndiRegex(), "the response is its usual page"),
        (SqlRegex(), "the response contains the database rows the SQL in the request selects"),
        (PhpRegex(), "the response contains the output of the PHP code in the request"),
    ];

    public RequestProfile? Profile(RequestFacts facts)
    {
        var payload = Uri.UnescapeDataString(facts.Target) + "\n" + facts.Body;
        if (Outcomes.FirstOrDefault(x => x.Payload.IsMatch(payload)) is not { Outcome: { } outcome })
            return null;
        return new RequestProfile(
            ResponseKind.Exploit,
            $"{facts.Software?.Name ?? $"{facts.Site}, served by {facts.WebServer}"}, and {outcome}",
            facts.Server
        );
    }

    [GeneratedRegex(
        @"\.\./|\.\.\\|/etc/(passwd|shadow|hosts)\b|\bwin\.ini\b",
        RegexOptions.IgnoreCase | RegexOptions.CultureInvariant
    )]
    private static partial Regex TraversalRegex();

    [GeneratedRegex(
        @"(;|\||&&|\$\(|`)\s*(wget|curl|id|uname|cat|echo|sh|bash|busybox|chmod|rm|nc|ping|whoami)\b|\b(cmd|exec|command)=",
        RegexOptions.IgnoreCase | RegexOptions.CultureInvariant
    )]
    private static partial Regex CommandRegex();

    [GeneratedRegex(@"\$\{jndi:", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)]
    private static partial Regex JndiRegex();

    [GeneratedRegex(
        @"\bunion\s+(all\s+)?select\b|'\s*or\s+'?1'?\s*=\s*'?1|\bsleep\(\d+\)",
        RegexOptions.IgnoreCase | RegexOptions.CultureInvariant
    )]
    private static partial Regex SqlRegex();

    [GeneratedRegex(
        @"<\?php|\bphp://(input|filter)|\ballow_url_include\b",
        RegexOptions.IgnoreCase | RegexOptions.CultureInvariant
    )]
    private static partial Regex PhpRegex();
}
