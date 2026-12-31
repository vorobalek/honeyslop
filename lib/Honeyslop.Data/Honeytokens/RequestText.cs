using Honeyslop.Data.Entities;
using Honeyslop.Data.Enums;

namespace Honeyslop.Data.Honeytokens;

// Where in a request a honeytoken is, however the client encoded it.
public sealed class RequestText(string host, string target, string? headers, string? cookies, string? body)
{
    private readonly ReadableText _target = new(target);

    private readonly (HoneytokenFields Field, ReadableText Text)[] _parts =
    [
        (HoneytokenFields.Headers, new ReadableText(headers)),
        (HoneytokenFields.Cookies, new ReadableText(cookies)),
        (HoneytokenFields.Body, new ReadableText(body)),
    ];

    // As logged: older requests have only the names of the cookies.
    public static RequestText Of(RequestRecord request)
    {
        var headers = LoggedHeader.Parse(request.Headers).ToLookup(x => x.IsCookie);
        return new RequestText(
            request.Host,
            request.Target,
            string.Join('\n', headers[false]),
            request.Cookies ?? string.Join("; ", headers[true].Select(x => x.Value)),
            request.Body
        );
    }

    // What reaches past the question mark is in the query.
    public static HoneytokenFields FieldOf(string target, TextMatch match)
    {
        var query = target.IndexOf('?');
        return query >= 0 && match.To > query ? HoneytokenFields.Query : HoneytokenFields.Path;
    }

    public HoneytokenFields Find(string value)
    {
        var found = host.Contains(value, StringComparison.OrdinalIgnoreCase)
            ? HoneytokenFields.Host
            : HoneytokenFields.None;
        found = _target.Find(value).Aggregate(found, (x, match) => x | FieldOf(target, match));
        return _parts.Where(x => x.Text.Has(value)).Aggregate(found, (x, part) => x | part.Field);
    }
}
