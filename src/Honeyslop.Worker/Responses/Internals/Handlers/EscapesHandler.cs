namespace Honeyslop.Worker.Responses.Internals.Handlers;

// Some models escape the body twice.
internal sealed class EscapesHandler : IResponseHandler
{
    public void Handle(ResponseDraft draft)
    {
        draft.Body = draft.IsBodiless ? string.Empty : Unescape(draft.Body.Replace("\0", string.Empty));
    }

    private static string Unescape(string body)
    {
        body = body.Replace("\\$", "$");
        return body.Contains('\n') || !body.Contains("\\n", StringComparison.Ordinal)
            ? body
            : body.Replace("\\r\\n", "\n").Replace("\\n", "\n").Replace("\\t", "\t");
    }
}
