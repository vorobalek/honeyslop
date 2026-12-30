using System.Security.Cryptography;
using System.Text;

namespace Honeyslop.Data.Requests;

public sealed record RequestKey(string Method,
    string Host,
    string Target,
    byte[] Hash) : EntryKey(Hash)
{
    public static RequestKey Create(string method, string host, string target)
    {
        var hash = SHA256.HashData(Encoding.UTF8.GetBytes($"{method}\n{host}\n{target}"));
        return new RequestKey(method, host, target, hash);
    }
}