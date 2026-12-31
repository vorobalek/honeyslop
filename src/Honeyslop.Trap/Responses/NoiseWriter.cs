using Honeyslop.Data.Responses;

namespace Honeyslop.Trap.Responses;

internal static class NoiseWriter
{
    public static Task TrickleAsync(
        HttpContext httpContext,
        string path,
        TimeSpan remaining,
        TimeProvider timeProvider,
        CancellationToken cancellationToken
    )
    {
        var response = httpContext.Response;
        var length = new FileInfo(path).Length;
        return Trickle.WriteAsync(
            response,
            HttpMethods.IsHead(httpContext.Request.Method) ? 0 : length,
            () => WriteHead(response, length),
            (from, count) => response.SendFileAsync(path, from, count, cancellationToken),
            remaining,
            timeProvider,
            cancellationToken
        );
    }

    public static async Task WriteAsync(HttpContext httpContext, string path, CancellationToken cancellationToken)
    {
        var response = httpContext.Response;
        WriteHead(response, new FileInfo(path).Length);
        if (!HttpMethods.IsHead(httpContext.Request.Method))
            await response.SendFileAsync(path, cancellationToken);
    }

    private static void WriteHead(HttpResponse response, long length)
    {
        response.StatusCode = StatusCodes.Status200OK;
        foreach (var header in SentResponse.NoiseHeaders)
            response.Headers[header.Name] = header.Value;
        response.ContentLength = length;
    }
}
