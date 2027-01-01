using System.Text.RegularExpressions;

namespace Honeyslop.Worker.Responses.Internals.Handlers;

// Puts a honeytoken the model left out into a secret, one filled here if there is any, wherever that secret is.
// Without one it goes where a page has a token nobody sees, and into anything but a page not at all.
internal sealed partial class HoneytokenHandler : IResponseHandler
{
    public void Handle(ResponseDraft draft)
    {
        if (draft.Context.Bait is not { Value: var honeytoken } || draft.Has(honeytoken))
            return;
        var secret = draft.Values.Secrets.FirstOrDefault(draft.Has)
            ?? SecretRegex().Matches(draft.Body).Select(x => x.Value).FirstOrDefault(x => !draft.Values.IsSent(x));
        if (secret is null)
        {
            if (draft.IsHtml)
                draft.Body = Hide(honeytoken, draft.Body);
            return;
        }

        var planted =
            honeytoken + RandomText.Pick(RandomText.Alphanumeric, Math.Max(0, secret.Length - honeytoken.Length));
        foreach (var header in draft.Headers)
            header.Value = header.Value.Replace(secret, planted, StringComparison.Ordinal);
        draft.Body = draft.Body.Replace(secret, planted, StringComparison.Ordinal);
    }

    private static string Hide(string value, string page)
    {
        var field = HiddenTokenRegex().Match(page);
        if (field.Success)
            return Put(page, field.Groups["value"].Index, field.Groups["value"].Length, value);
        // A search form, sent with GET, has no such field.
        var forms = FormRegex().Matches(page);
        if ((forms.FirstOrDefault(x => PostRegex().IsMatch(x.Value)) ?? forms.FirstOrDefault()) is { } form)
            return Put(
                page,
                form.Index + form.Length,
                0,
                $"\n<input type=\"hidden\" name=\"csrf_token\" value=\"{value}\">"
            );
        var head = HeadEndRegex().Match(page);
        return head.Success ? Put(page, head.Index, 0, $"<meta name=\"csrf-token\" content=\"{value}\">\n") : page;
    }

    private static string Put(string text, int index, int length, string value)
    {
        return string.Concat(text.AsSpan(0, index), value, text.AsSpan(index + length));
    }

    [GeneratedRegex(
        @"<input\b(?=[^>]*\btype\s*=\s*[""']?hidden\b)(?=[^>]*\bname\s*=\s*[""']?[^""'\s>]*(?:csrf|token|nonce))[^>]*?\bvalue\s*=\s*(?<quote>[""'])(?<value>[^""'<>]*)\k<quote>",
        RegexOptions.IgnoreCase | RegexOptions.CultureInvariant
    )]
    private static partial Regex HiddenTokenRegex();

    [GeneratedRegex(
        @"<form\b(?:[^>""']|""[^""]*""|'[^']*')*>",
        RegexOptions.IgnoreCase | RegexOptions.CultureInvariant
    )]
    private static partial Regex FormRegex();

    [GeneratedRegex(@"\bmethod\s*=\s*[""']?post\b", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)]
    private static partial Regex PostRegex();

    [GeneratedRegex("</head>", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)]
    private static partial Regex HeadEndRegex();

    // The value of a password, a key or a token with both letters and digits: in an assignment, define('...', '...'), XML, a hidden field or a connection string.
    // Keys of Google and AWS start in a way of their own.
    [GeneratedRegex(
        @"(?<=(?:password|passwd|pass|pwd|key|token|secret|salt)[""']?\s*(?:=>|[=:,>]|value\s*=)\s*[""']?|://[^\s:/@""']+:)(?!AIza|A[KS]IA)(?=[a-z]*[0-9])(?=[0-9]*[a-z])[a-z0-9]{8,64}(?![a-z0-9_./+=%$-])",
        RegexOptions.IgnoreCase | RegexOptions.CultureInvariant
    )]
    private static partial Regex SecretRegex();
}
