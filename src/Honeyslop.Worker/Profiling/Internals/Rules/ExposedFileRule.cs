namespace Honeyslop.Worker.Profiling.Internals.Rules;

internal sealed class ExposedFileRule : IProfileRule
{
    public RequestProfile? Profile(RequestFacts facts)
    {
        return FileNames.IsExposed(facts.Path)
            ? new RequestProfile(
                ResponseKind.File,
                $"the file {facts.FilePath}, readable on {facts.Site}, served by {facts.WebServer}",
                facts.WebServer
            )
            : null;
    }
}
