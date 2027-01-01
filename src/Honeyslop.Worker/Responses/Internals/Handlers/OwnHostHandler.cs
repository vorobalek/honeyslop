using System.Net;
using System.Text.RegularExpressions;

namespace Honeyslop.Worker.Responses.Internals.Handlers;

// A page loads nothing from elsewhere, and the names kept for documentation become the host.
internal sealed partial class OwnHostHandler : IResponseHandler
{
    public void Handle(ResponseDraft draft)
    {
        draft.Body = OnOwnHost(draft.Body, draft.Context.Host, draft.IsHtml);
    }

    private static string OnOwnHost(string body, string host, bool html)
    {
        var own = HostName(host);
        var onIp = IPAddress.TryParse(own, out _);
        if (own.Length > 0)
        {
            body = ReservedDomainRegex().Replace(body, onIp ? "localhost" : own);
            if (onIp)
                body = DocumentationAddressRegex().Replace(body, own);
        }

        if (!html)
            return body;

        string Local(Match match)
        {
            if (HostName(match.Groups["host"].Value).Equals(own, StringComparison.OrdinalIgnoreCase))
                return match.Value;
            var rest = match.Groups["rest"].Value;
            return match.Groups["prefix"].Value + (rest.StartsWith('/') ? rest : "/" + rest);
        }

        return ForeignCssUrlRegex().Replace(ForeignAttributeRegex().Replace(body, Local), Local);
    }

    private static string HostName(string host)
    {
        var value = host.Trim();
        if (value.StartsWith('['))
            return value.TrimStart('[').Split(']')[0];
        var colon = value.LastIndexOf(':');
        return colon > 0 && value.IndexOf(':') == colon ? value[..colon] : value;
    }

    [GeneratedRegex(
        @"\b(?:[a-z0-9-]+\.)*(?:example\.(?:com|org|net)|[a-z0-9-]+\.(?:test|example|invalid))\b",
        RegexOptions.IgnoreCase | RegexOptions.CultureInvariant
    )]
    private static partial Regex ReservedDomainRegex();

    [GeneratedRegex(@"\b(?:192\.0\.2|198\.51\.100|203\.0\.113)\.\d{1,3}\b", RegexOptions.CultureInvariant)]
    private static partial Regex DocumentationAddressRegex();

    [GeneratedRegex(
        @"(?<prefix>\b(?:src|href|action|poster|data|url)\s*=\s*[""']?)(?:https?:)?//(?<host>[^/""'\s>?#;]+)(?<rest>[^""'\s>;]*)",
        RegexOptions.IgnoreCase | RegexOptions.CultureInvariant
    )]
    private static partial Regex ForeignAttributeRegex();

    [GeneratedRegex(
        @"(?<prefix>\burl\(\s*[""']?)(?:https?:)?//(?<host>[^/""'\s)]+)(?<rest>[^""'\s)]*)",
        RegexOptions.IgnoreCase | RegexOptions.CultureInvariant
    )]
    private static partial Regex ForeignCssUrlRegex();
}
