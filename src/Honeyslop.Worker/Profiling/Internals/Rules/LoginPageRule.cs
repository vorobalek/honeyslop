namespace Honeyslop.Worker.Profiling.Internals.Rules;

internal sealed class LoginPageRule : IProfileRule
{
    public RequestProfile? Profile(RequestFacts facts)
    {
        return
            facts.Path is "/admin" or "/login" or "/signin"
            || facts.Path.StartsWith("/admin/", StringComparison.Ordinal)
            || facts.Path.StartsWith("/user/login", StringComparison.Ordinal)
            ? new RequestProfile(
                ResponseKind.App,
                $"the login page of {facts.Site}, served by {facts.WebServer}",
                facts.WebServer
            )
            : null;
    }
}
