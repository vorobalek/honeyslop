namespace Honeyslop.Worker.Profiling.Internals.Rules;

internal sealed class HomePageRule : IProfileRule
{
    public RequestProfile? Profile(RequestFacts facts)
    {
        return facts.Path is "/" or "/index.html" or "/index.htm" or "/index.php" or "/home"
            ? new RequestProfile(
                ResponseKind.Site,
                facts.IsAddress
                    ? $"the default page of a freshly installed web server at {facts.Host}, served by {facts.WebServer}"
                    : $"the home page of the website {facts.Host}, served by {facts.WebServer}",
                facts.WebServer
            )
            : null;
    }
}
