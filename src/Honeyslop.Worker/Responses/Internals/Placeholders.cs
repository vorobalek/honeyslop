namespace Honeyslop.Worker.Responses.Internals;

internal static class Placeholders
{
    public const string Blank =
        @"\byour[_-](?:[a-z]+[_-])*here\b|<\s*(?:placeholder|insert[^>]{0,40})\s*>|\[(?:insert|your) [^\]]{1,40}\]";

    public const string Weak = "(?:secret|secure_?pass(?:word)?|password|passwd|pass|changeme)";

    public const string KnownSignature = "SflKxwRJSMeKKF2QT4fwpMeJf36POk6yJV_adQssw5c";
}
