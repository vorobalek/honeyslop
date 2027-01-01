using System.Collections.Frozen;
using System.Text.RegularExpressions;
using Honeyslop.Data.Entities;
using Honeyslop.Data.Responses;

namespace Honeyslop.Worker.Responses.Internals.Handlers;

// Keeps the headers a response may have, and the client on this host.
internal sealed partial class HeaderHandler : IResponseHandler
{
    private static readonly FrozenSet<string> RequestHeaders = new[]
    {
        "Accept",
        "Accept-Charset",
        "Accept-Encoding",
        "Accept-Language",
        "Authorization",
        "Cookie",
        "DNT",
        "Expect",
        "Forwarded",
        "From",
        "Host",
        "If-Match",
        "If-Modified-Since",
        "If-None-Match",
        "If-Range",
        "If-Unmodified-Since",
        "Max-Forwards",
        "Origin",
        "Proxy-Authorization",
        "Range",
        "Referer",
        "Upgrade-Insecure-Requests",
        "User-Agent",
        "X-Forwarded-For",
        "X-Forwarded-Host",
        "X-Forwarded-Proto",
        "X-Real-IP",
    }.ToFrozenSet(StringComparer.OrdinalIgnoreCase);

    public void Handle(ResponseDraft draft)
    {
        var headers = new List<ResponseHeader>();
        foreach (var header in draft.Headers)
        {
            if (headers.Count >= Entry.ResponseHeadersMaxCount)
                break;

            var name = header.Name.Trim();
            if (
                !ResponseHeaderRules.IsName(name)
                || ResponseHeaderRules.IsSetByServer(name)
                || RequestHeaders.Contains(name)
                || name.Equals("Server", StringComparison.OrdinalIgnoreCase)
            )
                continue;

            var value = ResponseHeaderRules.CleanValue(header.Value);
            if (name.Equals("Set-Cookie", StringComparison.OrdinalIgnoreCase))
                value = CookieDomainRegex().Replace(value, string.Empty);
            else if (headers.Any(x => x.Name.Equals(name, StringComparison.OrdinalIgnoreCase)))
                continue;

            if (name.Equals("Location", StringComparison.OrdinalIgnoreCase))
                value = SanitizeLocation(value, draft.Context.Host);

            headers.Add(new ResponseHeader { Name = name, Value = value });
        }

        draft.ReplaceHeaders(headers);
    }

    private static string SanitizeLocation(string value, string host)
    {
        if (
            value.StartsWith('/')
            && !value.StartsWith("//", StringComparison.Ordinal)
            && !value.StartsWith("/\\", StringComparison.Ordinal)
        )
            return value;

        return
            Uri.TryCreate(value, UriKind.Absolute, out var uri)
            && (uri.Scheme == Uri.UriSchemeHttp || uri.Scheme == Uri.UriSchemeHttps)
            && uri.Host.Equals(host, StringComparison.OrdinalIgnoreCase)
            ? value
            : "/";
    }

    [GeneratedRegex(@";\s*domain\s*=[^;]*", RegexOptions.IgnoreCase)]
    private static partial Regex CookieDomainRegex();
}
