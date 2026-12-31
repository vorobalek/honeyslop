using System.Net;
using Honeyslop.Data.Entities;
using Microsoft.AspNetCore.WebUtilities;

namespace Honeyslop.Data.Responses;

// What the trap answers without an entry: the pages of nginx.
public static class BuiltInPages
{
    public static readonly ResponseHeader[] Headers =
    [
        new()
        {
            Name = "Server",
            Value = "nginx"
        },
        new()
        {
            Name = ResponseHeaderRules.ContentType,
            Value = "text/html"
        }
    ];

    public static string Body(int status)
    {
        var title = Title(status);
        return status < (int)HttpStatusCode.Ambiguous
            ? string.Empty
            : $"<html>\r\n<head><title>{title}</title></head>\r\n<body>\r\n" +
            $"<center><h1>{title}</h1></center>\r\n<hr><center>nginx</center>\r\n</body>\r\n</html>\r\n";
    }

    private static string Title(int status)
    {
        return status switch
        {
            405 => "405 Not Allowed",
            414 => "414 Request-URI Too Large",
            _ => $"{status} {ReasonPhrases.GetReasonPhrase(status)}".TrimEnd()
        };
    }
}
