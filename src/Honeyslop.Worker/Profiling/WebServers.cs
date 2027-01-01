namespace Honeyslop.Worker.Profiling;

// A host stays on one server.
public static class WebServers
{
    private static readonly string[] Sites =
    [
        "nginx/1.10.3 (Ubuntu)",
        "nginx/1.12.2",
        "nginx/1.14.0 (Ubuntu)",
        "nginx/1.14.2",
        "nginx/1.16.1",
        "nginx/1.17.10",
        "nginx/1.20.1",
        "openresty/1.15.8.3",
        "Apache/2.2.15 (CentOS)",
        "Apache/2.4.6 (CentOS) PHP/5.4.16",
        "Apache/2.4.18 (Ubuntu)",
        "Apache/2.4.25 (Debian)",
        "Apache/2.4.29 (Ubuntu)",
        "Apache/2.4.38 (Debian)",
        "Apache/2.4.46 (Win64) OpenSSL/1.1.1g PHP/7.4.11",
        "Microsoft-IIS/7.5",
        "Microsoft-IIS/8.5",
        "Microsoft-IIS/10.0",
        "LiteSpeed",
        "lighttpd/1.4.45",
    ];

    private static readonly string[] Devices =
    [
        "Boa/0.94.14rc21",
        "lighttpd/1.4.35",
        "mini_httpd/1.19 19dec2003",
        "GoAhead-Webs",
        "thttpd/2.25b 29dec2003",
    ];

    public static string Of(string host)
    {
        return Sites[Hash(host) % (uint)Sites.Length];
    }

    public static string OfDevice(string host)
    {
        return Devices[Hash(host) % (uint)Devices.Length];
    }

    public static string Apache(string host)
    {
        string[] apache = [.. Sites.Where(x => x.StartsWith("Apache/", StringComparison.Ordinal))];
        return apache[Hash(host) % (uint)apache.Length];
    }

    private static uint Hash(string host)
    {
        var hash = 2166136261u;
        foreach (var symbol in host.ToLowerInvariant())
            hash = (hash ^ symbol) * 16777619u;
        return hash;
    }
}
