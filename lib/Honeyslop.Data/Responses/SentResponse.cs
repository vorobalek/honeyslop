using Honeyslop.Data.Entities;
using Honeyslop.Data.Enums;

namespace Honeyslop.Data.Responses;

// What the trap sends, and what it sent to a logged request. A ready entry never changes: another response is another entry,
// and the old one is kept for as long as a request refers to it.
public sealed record SentResponse(int Status, ResponseHeader[] Headers, string? Body, NoiseTier? Noise = null)
{
    private const string Head = "HEAD";
    private const int NoContent = 204;
    private const int NotModified = 304;

    // Added to every response but noise.
    public static readonly ResponseHeader[] ProtectiveHeaders =
    [
        new()
        {
            Name = "Content-Security-Policy",
            Value = "sandbox; default-src 'none'; img-src 'self' data:; style-src 'self' 'unsafe-inline'; font-src 'self' data:"
        },
        new()
        {
            Name = "X-Content-Type-Options",
            Value = "nosniff"
        }
    ];

    public static readonly ResponseHeader[] NoiseHeaders =
    [
        new()
        {
            Name = "Content-Encoding",
            Value = "gzip"
        },
        new()
        {
            Name = ResponseHeaderRules.ContentType,
            Value = ResponseHeaderRules.DefaultContentType
        }
    ];

    public static bool TakesBody(string method, int status)
    {
        return TakesLength(status) && !method.Equals(Head, StringComparison.OrdinalIgnoreCase);
    }

    public static bool TakesLength(int status)
    {
        return status is not (NoContent or NotModified);
    }

    // Null when nothing was sent or it is not known any more.
    public static SentResponse? To(RequestRecord request, Entry? entry)
    {
        return request.Outcome switch
        {
            RequestOutcome.Hit or RequestOutcome.Generated => Of(request, entry),
            RequestOutcome.Abandoned when request.ResponseStarted != false => Of(request, entry),
            RequestOutcome.Static or RequestOutcome.Fallback => new SentResponse(
                request.ResponseStatus,
                [.. BuiltInPages.Headers, .. ProtectiveHeaders],
                TakesBody(request.Method, request.ResponseStatus) ? BuiltInPages.Body(request.ResponseStatus) : null),
            RequestOutcome.Noise => new SentResponse(200, NoiseHeaders, null, request.Noise),
            _ => null
        };
    }

    private static SentResponse? Of(RequestRecord request, Entry? entry)
    {
        return entry?.ResponseStatus is { } status
            ? new SentResponse(
                status,
                [.. entry.ResponseHeaders, .. ProtectiveHeaders],
                TakesBody(request.Method, status) ? entry.ResponseBody : null)
            : null;
    }
}
