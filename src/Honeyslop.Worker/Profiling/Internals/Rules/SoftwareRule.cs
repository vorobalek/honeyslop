namespace Honeyslop.Worker.Profiling.Internals.Rules;

internal sealed class SoftwareRule : IProfileRule
{
    public RequestProfile? Profile(RequestFacts facts)
    {
        return facts.Software is { } software
            ? new RequestProfile(software.Kind, software.Name, software.Server)
            : null;
    }
}
