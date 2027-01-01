using Honeyslop.Llm.Exceptions;
using Honeyslop.Worker.Llm;

namespace Honeyslop.Worker.Responses.Internals.Handlers;

internal sealed class HoneytokenCheckHandler : IResponseHandler
{
    public void Handle(ResponseDraft draft)
    {
        if (draft.Context.Bait is not { } bait)
            return;
        if (draft.Has(bait.Value))
            draft.Honeytoken = bait.Value;
        // Where the status allows no body, there may be nowhere to put it.
        else if (bait.Required && !draft.IsBodiless)
            throw new LlmException(Rejections.NoHoneytoken + bait.Value);
    }
}
