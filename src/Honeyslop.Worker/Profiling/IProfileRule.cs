namespace Honeyslop.Worker.Profiling;

// Recognises one sort of request. The rules are asked in the order of their registration, and the first profile counts.
public interface IProfileRule
{
    RequestProfile? Profile(RequestFacts facts);
}
