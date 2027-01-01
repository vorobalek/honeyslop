using System.Text.RegularExpressions;

namespace Honeyslop.Worker.Profiling;

// Software that a path belongs to, the first match counts.
public sealed record KnownSoftware(ResponseKind Kind, string Name, string Server)
{
    private static readonly (Regex Path, ResponseKind Kind, string Subject, Func<string, string> Server)[] Known =
    [
        (Patterns.Path(@"^/hnap1"), ResponseKind.Device, "D-Link DIR-850L home router, HNAP interface", _ =>
            "Linux, HTTP/1.1, DIR-850L Ver 1.13"
        ),
        (Patterns.Path(@"^/isapi/"), ResponseKind.Device, "Hikvision IP camera, ISAPI interface", _ => "App-webs/"),
        (Patterns.Path(@"^/sdk/weblanguage"), ResponseKind.Device, "Hikvision IP camera", _ => "App-webs/"),
        (Patterns.Path(@"^/onvif/"), ResponseKind.Device, "IP camera, ONVIF device service", _ => "gSOAP/2.8"),
        (Patterns.Path(@"^/cgi-bin/luci"), ResponseKind.App, "OpenWrt router, LuCI web interface", _ => string.Empty),
        (Patterns.Path(@"^/boaform/"), ResponseKind.App, "Realtek-based home router web interface", _ =>
            "Boa/0.94.14rc21"
        ),
        (Patterns.Path(@"^/goform/"), ResponseKind.App, "Tenda home router web interface", _ => "GoAhead-Webs"),
        (Patterns.Path(@"^/gponform/"), ResponseKind.App, "GPON fibre home router web interface", _ => "Boa/0.93.15"),
        (Patterns.Path(@"^/setup\.cgi"), ResponseKind.App, "Netgear home router web interface", _ =>
            "mini_httpd/1.19 19dec2003"
        ),
        (Patterns.Path(@"^/webfig"), ResponseKind.App, "MikroTik RouterOS WebFig", _ => string.Empty),
        (
            Patterns.Path(@"^/cgi-bin/"),
            ResponseKind.Device,
            "embedded Linux device with a CGI web interface",
            WebServers.OfDevice
        ),
        (Patterns.Path(@"^/sdk(/|$)"), ResponseKind.Api, "VMware ESXi SOAP API", _ => string.Empty),
        (
            Patterns.Path(@"^/wp-admin/(setup-config|install)\.php"),
            ResponseKind.App,
            "WordPress installer, first step",
            WebServers.Of
        ),
        (
            Patterns.Path(@"^/wp-content/plugins/(?<name>[^/]+)"),
            ResponseKind.App,
            "WordPress plugin {name}",
            WebServers.Of
        ),
        (Patterns.Path(@"^/(wp-login\.php|wp-admin|wp-)"), ResponseKind.App, "WordPress 5", WebServers.Of),
        (Patterns.Path(@"^/xmlrpc\.php"), ResponseKind.Api, "WordPress XML-RPC endpoint", WebServers.Of),
        (Patterns.Path(@"^/(phpmyadmin|pma|myadmin)"), ResponseKind.App, "phpMyAdmin 4", WebServers.Of),
        (Patterns.Path(@"^/(manager|host-manager)/html"), ResponseKind.App, "Apache Tomcat Manager", _ =>
            "Apache-Coyote/1.1"
        ),
        (Patterns.Path(@"^/solr/admin/"), ResponseKind.Api, "Apache Solr admin API", _ => "Jetty(8.1.10.v20130312)"),
        (Patterns.Path(@"^/solr"), ResponseKind.App, "Apache Solr admin UI", _ => "Jetty(8.1.10.v20130312)"),
        (Patterns.Path(@"^/(jenkins|script$|scripttext$)"), ResponseKind.App, "Jenkins", _ => "Jetty(9.4.z-SNAPSHOT)"),
        (Patterns.Path(@"^/(owa|ecp)(/|$)"), ResponseKind.App, "Microsoft Exchange Outlook Web App", _ =>
            "Microsoft-IIS/8.5"
        ),
        (Patterns.Path(@"^/autodiscover/"), ResponseKind.Api, "Microsoft Exchange Autodiscover", _ =>
            "Microsoft-IIS/8.5"
        ),
        (Patterns.Path(@"^/ews/"), ResponseKind.Api, "Microsoft Exchange Web Services", _ => "Microsoft-IIS/8.5"),
        (Patterns.Path(@"^/remote/(login|fgt_lang)"), ResponseKind.App, "FortiGate SSL VPN portal", _ =>
            "xxxxxxxx-xxxxx"
        ),
        (Patterns.Path(@"^/\+cscoe\+/"), ResponseKind.App, "Cisco ASA AnyConnect portal", _ => string.Empty),
        (Patterns.Path(@"^/dana-na/"), ResponseKind.App, "Pulse Secure VPN portal", _ => string.Empty),
        (Patterns.Path(@"^/vpn/"), ResponseKind.App, "Citrix Gateway", _ => string.Empty),
        (Patterns.Path(@"^/administrator"), ResponseKind.App, "Joomla 3 administrator", WebServers.Of),
        (
            Patterns.Path(@"^/(phpinfo|info|php_info|test)\.php"),
            ResponseKind.App,
            "phpinfo() page of PHP 7",
            WebServers.Of
        ),
        (Patterns.Path(@"^/server-status"), ResponseKind.App, "Apache mod_status page", WebServers.Apache),
        (Patterns.Path(@"^/actuator"), ResponseKind.Api, "Spring Boot Actuator", _ => string.Empty),
        (Patterns.Path(@"^/v2/(_catalog|$)"), ResponseKind.Api, "Docker Registry HTTP API v2", _ => string.Empty),
        (Patterns.Path(@"^/(containers/json|images/json|info$|version$)"), ResponseKind.Api, "Docker Engine API", _ =>
            "Docker/19.03.12 (linux)"
        ),
        (
            Patterns.Path(@"^/(api/v1/(pods|namespaces|nodes|secrets)|apis(/|$))"),
            ResponseKind.Api,
            "Kubernetes API server",
            _ => string.Empty
        ),
        (Patterns.Path(@"^/_(cat|cluster|nodes|search|all)"), ResponseKind.Api, "Elasticsearch 6", _ => string.Empty),
        (Patterns.Path(@"^/graphql"), ResponseKind.Api, "GraphQL API of {host}", WebServers.Of),
    ];

    public static KnownSoftware? Of(string host, string path)
    {
        return Known
            .Select(x => (x.Kind, Match: x.Path.Match(path), x.Subject, x.Server))
            .Where(x => x.Match.Success)
            .Select(x => new KnownSoftware(
                x.Kind,
                x.Subject.Replace("{name}", x.Match.Groups["name"].Value).Replace("{host}", host),
                x.Server(host)
            ))
            .FirstOrDefault();
    }
}
