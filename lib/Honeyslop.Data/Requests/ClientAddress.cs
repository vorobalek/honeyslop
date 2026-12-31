using System.Net;

namespace Honeyslop.Data.Requests;

// A client has one address however it connected: ::ffff:192.0.2.1 of a dual-stack socket is 192.0.2.1.
public static class ClientAddress
{
    public static string Of(IPAddress address)
    {
        return (address.IsIPv4MappedToIPv6 ? address.MapToIPv4() : address).ToString();
    }

    public static string? ParseOrDefault(string? text)
    {
        return IPAddress.TryParse(text?.Trim(), out var address) ? Of(address) : null;
    }
}
