namespace Honeyslop.Trap.Responses;

internal static class ResponseWriter
{
    private const string ContentSecurityPolicy =
        "sandbox; default-src 'none'; img-src 'self' data:; style-src 'self' 'unsafe-inline'; font-src 'self' data:";

    public static Task TrickleAsync(
        HttpContext httpContext,
        CachedResponse response,
        TimeSpan remaining,
        TimeProvider timeProvider,
        CancellationToken cancellationToken)
    {
        var body = HasBody(httpContext, response) ? response.Body : [];
        return Trickle.WriteAsync(
            httpContext.Response,
            body.Length,
            () => WriteHead(httpContext, response),
            (from, count) => httpContext.Response.Body.WriteAsync(body.AsMemory((int)from, (int)count), cancellationToken).AsTask(),
            remaining,
            timeProvider,
            cancellationToken);
    }

    public static async Task WriteAsync(
        HttpContext httpContext,
        CachedResponse response,
        CancellationToken cancellationToken)
    {
        WriteHead(httpContext, response);
        if (HasBody(httpContext, response))
            await httpContext.Response.Body.WriteAsync(response.Body, cancellationToken);
    }

    private static bool HasBody(HttpContext httpContext, CachedResponse response)
    {
        return response.Status is not (StatusCodes.Status204NoContent or StatusCodes.Status304NotModified) &&
               !HttpMethods.IsHead(httpContext.Request.Method) &&
               response.Body.Length > 0;
    }

    private static void WriteHead(HttpContext httpContext, CachedResponse response)
    {
        var httpResponse = httpContext.Response;
        httpResponse.StatusCode = response.Status;
        foreach (var header in response.Headers)
            httpResponse.Headers.Append(header.Name, header.Value);
        httpResponse.Headers.ContentSecurityPolicy = ContentSecurityPolicy;
        httpResponse.Headers.XContentTypeOptions = "nosniff";

        if (response.Status is not (StatusCodes.Status204NoContent or StatusCodes.Status304NotModified))
            httpResponse.ContentLength = response.Body.Length;
    }
}