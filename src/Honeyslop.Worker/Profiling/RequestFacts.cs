using System.Net;
using Honeyslop.Data.Entities;

namespace Honeyslop.Worker.Profiling;

// What the rules of a profile look at.
public sealed class RequestFacts
{
    public RequestFacts(string host, string target, string? body)
    {
        (Host, Target, Body) = (host, target, body);
        FilePath = LocalPath(target);
        Path = FilePath.ToLowerInvariant();
        IsAddress = IPAddress.TryParse(host, out _);
        WebServer = WebServers.Of(host);
        Software = KnownSoftware.Of(host, Path);
    }

    public string Host { get; }

    public string Target { get; }

    public string? Body { get; }

    // As the client wrote it, without the query.
    public string FilePath { get; }

    public string Path { get; }

    public bool IsAddress { get; }

    public string WebServer { get; }

    public KnownSoftware? Software { get; }

    public string Site => IsAddress ? $"the web server at {Host}" : $"the website {Host}";

    public string Server => Software?.Server ?? WebServer;

    // Null where no single request is answered.
    public static RequestFacts? Of(Entry entry)
    {
        return entry is { Host: { } host, Target: { } target }
            ? new RequestFacts(host, target, entry.RequestBody)
            : null;
    }

    public static string LocalPath(string target)
    {
        var questionMark = target.IndexOf('?');
        return Uri.UnescapeDataString(questionMark >= 0 ? target[..questionMark] : target);
    }
}
