using System.Security.Cryptography;
using System.Text;
using System.Text.RegularExpressions;
using Honeyslop.Worker.Profiling;

namespace Honeyslop.Worker.Responses.Internals.Responders;

// A hash or the name of a branch: the same one for a host every time.
internal sealed partial class GitReferenceResponder : IResponder
{
    public GeneratedResponse? Respond(ResponseContext context)
    {
        var profile = context.Policy.Profile;
        if (profile.Kind != ResponseKind.File)
            return null;
        var path = RequestFacts.LocalPath(context.Target);
        if (ReferenceRegex().Match(path) is not { Success: true } reference)
            return null;

        var host = context.Host.ToLowerInvariant();
        return new GeneratedResponse(
            StatusCodes.Status200OK,
            ServerHeaders.Of(profile.Server, ("Content-Type", "application/octet-stream"), ("Accept-Ranges", "bytes")),
            reference.Groups["file"].Value == "HEAD"
                ? $"ref: refs/heads/{(Hash(host)[0] < 0x80 ? "master" : "main")}\n"
                : Convert.ToHexStringLower(Hash(host + path)) + "\n"
        );
    }

    private static byte[] Hash(string value)
    {
        return SHA1.HashData(Encoding.UTF8.GetBytes(value));
    }

    [GeneratedRegex(
        @"/\.git/(?<file>HEAD|ORIG_HEAD|refs/(?:heads|remotes|tags)/[^/]+(?:/[^/]+)*)$",
        RegexOptions.CultureInvariant
    )]
    private static partial Regex ReferenceRegex();
}
