using System.Text;
using Honeyslop.Data.Requests;
using Honeyslop.Data.Responses;

namespace Honeyslop.Trap.Responses;

public static class StaticResponses
{
    public static readonly CachedResponse NotFound = Create(StatusCodes.Status404NotFound);
    public static readonly CachedResponse MethodNotAllowed = Create(StatusCodes.Status405MethodNotAllowed);
    public static readonly CachedResponse UriTooLong = Create(StatusCodes.Status414UriTooLong);
    public static readonly CachedResponse BadRequest = Create(StatusCodes.Status400BadRequest);

    public static CachedResponse For(ClassificationKind kind)
    {
        return kind switch
        {
            ClassificationKind.MethodNotAllowed => MethodNotAllowed,
            ClassificationKind.UriTooLong => UriTooLong,
            ClassificationKind.BadRequest => BadRequest,
            _ => NotFound,
        };
    }

    public static CachedResponse WithStatus(int status)
    {
        return status switch
        {
            StatusCodes.Status400BadRequest => BadRequest,
            StatusCodes.Status404NotFound => NotFound,
            StatusCodes.Status405MethodNotAllowed => MethodNotAllowed,
            StatusCodes.Status414UriTooLong => UriTooLong,
            _ => Create(status),
        };
    }

    private static CachedResponse Create(int status)
    {
        return new CachedResponse(0, status, BuiltInPages.Headers, Encoding.ASCII.GetBytes(BuiltInPages.Body(status)));
    }
}
