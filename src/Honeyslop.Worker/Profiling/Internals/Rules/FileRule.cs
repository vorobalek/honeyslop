namespace Honeyslop.Worker.Profiling.Internals.Rules;

internal sealed class FileRule : IProfileRule
{
    public RequestProfile? Profile(RequestFacts facts)
    {
        return FileNames.IsFile(facts.Path)
            ? new RequestProfile(
                ResponseKind.File,
                $"the file {facts.FilePath} on {facts.Site}, served by {facts.WebServer}",
                facts.WebServer,
                true
            )
            : null;
    }
}
