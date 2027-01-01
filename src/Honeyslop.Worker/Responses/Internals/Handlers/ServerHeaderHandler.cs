namespace Honeyslop.Worker.Responses.Internals.Handlers;

// A model names another server every time.
internal sealed class ServerHeaderHandler : IResponseHandler
{
    public void Handle(ResponseDraft draft)
    {
        if (draft.Context.Policy.Profile.Server is { Length: > 0 } server)
            draft.SetHeader("Server", server);
    }
}
