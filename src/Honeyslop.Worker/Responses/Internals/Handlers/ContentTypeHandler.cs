using Honeyslop.Data.Responses;

namespace Honeyslop.Worker.Responses.Internals.Handlers;

internal sealed class ContentTypeHandler : IResponseHandler
{
    public void Handle(ResponseDraft draft)
    {
        var contentType = draft.Header(ResponseHeaderRules.ContentType);
        if (contentType is null || string.IsNullOrWhiteSpace(contentType.Value))
            draft.SetHeader(ResponseHeaderRules.ContentType, ResponseHeaderRules.DefaultContentType);
        else if (
            IsTextual(contentType.Value) && !contentType.Value.Contains("charset", StringComparison.OrdinalIgnoreCase)
        )
            contentType.Value += "; charset=utf-8";
    }

    private static bool IsTextual(string contentType)
    {
        return contentType.StartsWith("text/", StringComparison.OrdinalIgnoreCase)
            || contentType.Contains("json", StringComparison.OrdinalIgnoreCase)
            || contentType.Contains("xml", StringComparison.OrdinalIgnoreCase)
            || contentType.Contains("javascript", StringComparison.OrdinalIgnoreCase);
    }
}
