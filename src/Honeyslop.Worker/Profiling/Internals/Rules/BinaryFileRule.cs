namespace Honeyslop.Worker.Profiling.Internals.Rules;

internal sealed class BinaryFileRule : IProfileRule
{
    public RequestProfile? Profile(RequestFacts facts)
    {
        return FileNames.IsBinary(facts.Path)
            ? new RequestProfile(
                ResponseKind.File,
                $"the file {facts.FilePath} on {facts.Site}, served by {facts.WebServer}",
                facts.WebServer,
                true
            )
            : null;
    }
}
