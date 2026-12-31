using System.Collections.Frozen;
using System.Text.RegularExpressions;
using Honeyslop.Data.Entities;

namespace Honeyslop.Data.Responses;

// What a stored header must be for the trap to send it: whoever writes a response asks here.
public static partial class ResponseHeaderRules
{
    public const string ContentType = "Content-Type";
    public const string DefaultContentType = "text/html; charset=utf-8";

    private static readonly FrozenSet<string> SetByServer = new[]
    {
        "Access-Control-Allow-Credentials",
        "Alt-Svc",
        "Clear-Site-Data",
        "Connection",
        "Content-Encoding",
        "Content-Length",
        "Content-Security-Policy",
        "Content-Security-Policy-Report-Only",
        "Date",
        "Keep-Alive",
        "Link",
        "Proxy-Authenticate",
        "Proxy-Connection",
        "Refresh",
        "Strict-Transport-Security",
        "TE",
        "Trailer",
        "Transfer-Encoding",
        "Upgrade",
        "X-Content-Type-Options",
    }.ToFrozenSet(StringComparer.OrdinalIgnoreCase);

    public static bool IsSetByServer(string name)
    {
        return SetByServer.Contains(name);
    }

    public static bool IsName(string name)
    {
        return name.Length <= ResponseHeader.NameMaxLength && NameRegex().IsMatch(name);
    }

    public static bool IsValue(string value)
    {
        return value.Length <= ResponseHeader.ValueMaxLength && value.All(IsSendable);
    }

    public static string CleanValue(string value)
    {
        return string.Concat(value.Where(IsSendable).Take(ResponseHeader.ValueMaxLength)).Trim();
    }

    // Kestrel fails the whole response on anything else.
    private static bool IsSendable(char symbol)
    {
        return symbol is '\t' or >= ' ' and <= '~';
    }

    [GeneratedRegex(@"^[!#$%&'*+\-.^_`|~0-9A-Za-z]+\z")]
    private static partial Regex NameRegex();
}
