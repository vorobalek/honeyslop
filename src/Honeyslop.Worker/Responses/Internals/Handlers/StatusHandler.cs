using Honeyslop.Llm.Exceptions;
using Honeyslop.Worker.Llm;

namespace Honeyslop.Worker.Responses.Internals.Handlers;

internal sealed class StatusHandler : IResponseHandler
{
    public void Handle(ResponseDraft draft)
    {
        if (draft.Status is < 200 or > 599)
            draft.Status = StatusCodes.Status200OK;
        if (!draft.Context.Policy.Accepts(draft.Status))
            throw new LlmException(Rejections.Refused + draft.Status);
    }
}
