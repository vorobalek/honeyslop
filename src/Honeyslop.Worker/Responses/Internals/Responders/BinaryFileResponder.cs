using Honeyslop.Worker.Profiling;

namespace Honeyslop.Worker.Responses.Internals.Responders;

// No model writes a binary file.
internal sealed class BinaryFileResponder(INotFoundPages notFoundPages) : IResponder
{
    public GeneratedResponse? Respond(ResponseContext context)
    {
        return
            context.Policy is { MayRefuse: true, Profile.Kind: ResponseKind.File }
            && FileNames.IsBinary(RequestFacts.LocalPath(context.Target))
            ? notFoundPages.For(context.Policy.Profile.Server, context.Host, context.Target)
            : null;
    }
}
