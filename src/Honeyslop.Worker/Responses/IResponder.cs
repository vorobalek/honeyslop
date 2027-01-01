namespace Honeyslop.Worker.Responses;

// Answers a request without a model, or leaves it to the next one. The responders are asked in the order of their registration,
// and not at all where the owner of the server described the response.
public interface IResponder
{
    GeneratedResponse? Respond(ResponseContext context);
}
