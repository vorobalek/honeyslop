using Honeyslop.Data.Entities;

namespace Honeyslop.Worker.Responses.Internals;

internal static class ServerHeaders
{
    public static List<ResponseHeader> Of(string server, params (string Name, string Value)[] headers)
    {
        List<ResponseHeader> result = [.. headers.Select(x => new ResponseHeader { Name = x.Name, Value = x.Value })];
        if (server.Length > 0)
            result.Add(new ResponseHeader { Name = "Server", Value = server });
        return result;
    }
}
