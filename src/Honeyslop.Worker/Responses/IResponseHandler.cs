namespace Honeyslop.Worker.Responses;

// One step between what a model wrote and what is served. The handlers run in the order of their registration.
// One that turns the response down throws an LlmException.
public interface IResponseHandler
{
    void Handle(ResponseDraft draft);
}
