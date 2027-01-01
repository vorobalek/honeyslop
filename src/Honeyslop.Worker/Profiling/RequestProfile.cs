namespace Honeyslop.Worker.Profiling;

public sealed record RequestProfile(ResponseKind Kind, string Subject, string Server, bool Refusable = false);
