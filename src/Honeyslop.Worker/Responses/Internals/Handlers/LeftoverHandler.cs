using System.Text.RegularExpressions;
using Honeyslop.Llm.Exceptions;
using Honeyslop.Worker.Llm;

namespace Honeyslop.Worker.Responses.Internals.Handlers;

// What the placeholder rules leave only the model can write.
internal sealed partial class LeftoverHandler : IResponseHandler
{
    public void Handle(ResponseDraft draft)
    {
        if (LeftoverRegex().Matches(draft.Body).FirstOrDefault(x => !draft.Values.IsSent(x.Value)) is { } leftover)
            throw new LlmException(Rejections.Placeholder + leftover.Value);
    }

    [GeneratedRegex(
        Placeholders.Blank
            + "|"
            + Placeholders.KnownSignature
            + @"|lorem ipsum|eyJzdWIiOiIxMjM0NTY3ODkwIiwibmFtZSI6IkpvaG4gRG9lI|\b(?:password|passwd|username|user|login|token|key|session(?: token| id)?|credentials?)\s+example\b|\bexample\s+(?:password|username|user|login|token|key|credentials?)\b",
        RegexOptions.IgnoreCase | RegexOptions.CultureInvariant
    )]
    private static partial Regex LeftoverRegex();
}
