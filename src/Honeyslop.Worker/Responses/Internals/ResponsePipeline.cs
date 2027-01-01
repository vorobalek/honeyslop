namespace Honeyslop.Worker.Responses.Internals;

internal sealed class ResponsePipeline(IEnumerable<IResponseHandler> handlers) : IResponsePipeline
{
    private readonly IResponseHandler[] _handlers = [.. handlers];

    public GeneratedResponse Process(GeneratedResponse response, ResponseContext context)
    {
        var draft = new ResponseDraft(response, context);
        foreach (var handler in _handlers)
        {
            handler.Handle(draft);
            if (draft.IsComplete)
                break;
        }

        return draft.ToResponse();
    }
}
