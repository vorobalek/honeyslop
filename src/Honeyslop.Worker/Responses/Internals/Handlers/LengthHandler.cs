using Honeyslop.Data.Entities;

namespace Honeyslop.Worker.Responses.Internals.Handlers;

internal sealed class LengthHandler : IResponseHandler
{
    public void Handle(ResponseDraft draft)
    {
        if (draft.Body.Length > Entry.ResponseBodyMaxLength)
            draft.Body = draft.Body[..Entry.ResponseBodyMaxLength];
    }
}
