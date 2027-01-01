namespace Honeyslop.Worker.Responses.Internals.Handlers;

// The page of the web server itself is better than what a model makes of it.
internal sealed class NotFoundHandler(INotFoundPages notFoundPages) : IResponseHandler
{
    public void Handle(ResponseDraft draft)
    {
        var (policy, status) = (draft.Context.Policy, draft.Status);
        if (
            policy is { ByOwner: false, MayRefuse: true }
            && status == StatusCodes.Status404NotFound
            && notFoundPages.For(policy.Profile.Server, draft.Context.Host, draft.Context.Target) is { } page
        )
            draft.Complete(page);
    }
}
