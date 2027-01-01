using Honeyslop.Data.Entities;

namespace Honeyslop.Worker.Profiling.Internals;

internal sealed class RequestProfiler(IEnumerable<IProfileRule> rules) : IRequestProfiler
{
    private static readonly RequestProfile StaticFiles = new(ResponseKind.File, "static files", string.Empty);

    private readonly IProfileRule[] _rules = [.. rules];

    public RequestProfile Profile(Entry entry)
    {
        if (RequestFacts.Of(entry) is not { } facts)
            return StaticFiles;
        return _rules.Select(x => x.Profile(facts)).FirstOrDefault(x => x is not null)
            ?? new RequestProfile(
                ResponseKind.Site,
                $"the page {facts.FilePath} of {facts.Site}, served by {facts.WebServer}",
                facts.WebServer,
                true
            );
    }
}
