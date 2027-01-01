using System.Collections.Frozen;
using System.Net;
using System.Text.RegularExpressions;
using Honeyslop.Data.Entities;
using Honeyslop.Data.Responses;
using Honeyslop.Llm.Exceptions;
using Honeyslop.Worker.Llm;

namespace Honeyslop.Worker.Responses.Internals;

internal sealed partial class ResponseSanitizer(TimeProvider timeProvider) : IResponseSanitizer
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

    public GeneratedResponse Sanitize(GeneratedResponse response, Entry entry, AnswerPolicy policy, Bait? bait = null)
    {
        var host = entry.Host ?? string.Empty;
        var status = response.Status is >= 200 and <= 599 ? response.Status : StatusCodes.Status200OK;
        if (!policy.Accepts(status))
            throw new LlmException(Rejections.Refused + status);

        var placeholders = new PlaceholderFiller(
            timeProvider.GetUtcNow(),
            $"{entry.Target}\n{entry.RequestHeaders}\n{entry.RequestBody}\n{entry.Guidance}",
            bait?.Value
        );
        var headers = new List<ResponseHeader>();
        foreach (var header in response.Headers)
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

            var value = ResponseHeaderRules.CleanValue(placeholders.Fill(header.Value));
            if (name.Equals("Set-Cookie", StringComparison.OrdinalIgnoreCase))
                value = CookieDomainRegex().Replace(value, string.Empty);
            else if (headers.Any(x => x.Name.Equals(name, StringComparison.OrdinalIgnoreCase)))
                continue;

            if (name.Equals("Location", StringComparison.OrdinalIgnoreCase))
                value = SanitizeLocation(value, host);

            headers.Add(new ResponseHeader { Name = name, Value = value });
        }

        if (policy.Profile.Server.Length > 0)
            headers.Add(new ResponseHeader { Name = "Server", Value = policy.Profile.Server });

        var contentType = headers.FirstOrDefault(x =>
            x.Name.Equals(ResponseHeaderRules.ContentType, StringComparison.OrdinalIgnoreCase)
        );
        if (contentType is null || string.IsNullOrWhiteSpace(contentType.Value))
        {
            headers.RemoveAll(x => x.Name.Equals(ResponseHeaderRules.ContentType, StringComparison.OrdinalIgnoreCase));
            headers.Add(
                new ResponseHeader
                {
                    Name = ResponseHeaderRules.ContentType,
                    Value = ResponseHeaderRules.DefaultContentType,
                }
            );
        }
        else if (
            IsTextual(contentType.Value) && !contentType.Value.Contains("charset", StringComparison.OrdinalIgnoreCase)
        )
        {
            contentType.Value += "; charset=utf-8";
        }

        var body = IsBodiless(status)
            ? string.Empty
            : placeholders.Fill(UnescapeOverEscaped(response.Body.Replace("\0", string.Empty)));
        placeholders.EnsureFilled(body);
        Refuse(body);
        var html = IsHtml(
            headers.First(x => x.Name.Equals(ResponseHeaderRules.ContentType, StringComparison.OrdinalIgnoreCase)).Value
        );
        body = OnOwnHost(body, host, html);
        if (bait is not null && !Has(headers, body, bait.Value))
            body = placeholders.Plant(headers, body, html);
        if (body.Length > Entry.ResponseBodyMaxLength)
            body = body[..Entry.ResponseBodyMaxLength];

        var baited = bait is not null && Has(headers, body, bait.Value);
        // Where the status allows no body, there may be nowhere to put it.
        if (bait is { Required: true } && !baited && !IsBodiless(status))
            throw new LlmException(Rejections.NoHoneytoken + bait.Value);

        return new GeneratedResponse(status, headers, body, baited ? bait!.Value : null);
    }

    private static bool Has(List<ResponseHeader> headers, string body, string value)
    {
        return body.Contains(value, StringComparison.Ordinal)
            || headers.Any(x => x.Value.Contains(value, StringComparison.Ordinal));
    }

    private static bool IsBodiless(int status)
    {
        return status is StatusCodes.Status204NoContent or StatusCodes.Status304NotModified;
    }

    private static void Refuse(string body)
    {
        if (DisclosureRegex().Match(body) is { Success: true } disclosure)
            throw new LlmException(Rejections.GivesAway + disclosure.Value);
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

    private static bool IsHtml(string contentType)
    {
        return contentType.Contains("html", StringComparison.OrdinalIgnoreCase);
    }

    private static string UnescapeOverEscaped(string body)
    {
        body = body.Replace("\\$", "$");
        return body.Contains('\n') || !body.Contains("\\n", StringComparison.Ordinal)
            ? body
            : body.Replace("\\r\\n", "\n").Replace("\\n", "\n").Replace("\\t", "\t");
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

    private static bool IsTextual(string contentType)
    {
        return contentType.StartsWith("text/", StringComparison.OrdinalIgnoreCase)
            || contentType.Contains("json", StringComparison.OrdinalIgnoreCase)
            || contentType.Contains("xml", StringComparison.OrdinalIgnoreCase)
            || contentType.Contains("javascript", StringComparison.OrdinalIgnoreCase);
    }

    [GeneratedRegex(@";\s*domain\s*=[^;]*", RegexOptions.IgnoreCase)]
    private static partial Regex CookieDomainRegex();

    [GeneratedRegex(
        @"\bhoneypots?\b|\blanguage model\b|\bas an ai\b|\bai[- ]generated\b|\bgenerated by (?:an )?ai\b|\bsimulated\b|\bvulnerable\b|\bfile contains sensitive\b|\bbackup of sensitive\b|\bshould (?:never|not) be (?:exposed|shared) publicly\b|\bdemonstration\b|\bdo not attempt\b|\bno real data\b|\bthis is an? (?:demo|test|fake|sample|mock)\b|\bfor (?:educational|demonstration|testing|illustration) purposes\b|\b(?:dummy|fake) (?:data|credentials|values?)\b",
        RegexOptions.IgnoreCase | RegexOptions.CultureInvariant
    )]
    private static partial Regex DisclosureRegex();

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
