namespace Honeyslop.Worker.Profiling.Internals.Rules;

internal sealed class ApiRule : IProfileRule
{
    public RequestProfile? Profile(RequestFacts facts)
    {
        return
            facts.Path.StartsWith("/api/", StringComparison.Ordinal)
            || facts.Path.StartsWith("/v1/", StringComparison.Ordinal)
            || facts.Path.StartsWith("/rest/", StringComparison.Ordinal)
            ? new RequestProfile(
                ResponseKind.Api,
                $"the JSON API of {facts.Site}, served by {facts.WebServer}",
                facts.WebServer
            )
            : null;
    }
}
