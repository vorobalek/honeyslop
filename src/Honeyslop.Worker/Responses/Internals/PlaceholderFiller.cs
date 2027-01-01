using System.Buffers.Text;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using System.Text.RegularExpressions;
using Honeyslop.Data.Entities;
using Honeyslop.Llm.Exceptions;
using Honeyslop.Worker.Honeytokens;
using Honeyslop.Worker.Llm;

namespace Honeyslop.Worker.Responses.Internals;

// Small models write values they know by heart whatever the prompt says, so code puts random ones of the same form in their place.
// One filler serves one response: a value repeated there stays the same everywhere, and one the client sent or the owner asked for is kept.
// So is one with the honeytoken in it.
internal sealed partial class PlaceholderFiller(DateTimeOffset now, string sent, string? honeytoken)
{
    private const string Blank =
        @"\byour[_-](?:[a-z]+[_-])*here\b|<\s*(?:placeholder|insert[^>]{0,40})\s*>|\[(?:insert|your) [^\]]{1,40}\]";

    private const string Weak = "(?:secret|secure_?pass(?:word)?|password|passwd|pass|changeme)";

    private const string KnownSignature = "SflKxwRJSMeKKF2QT4fwpMeJf36POk6yJV_adQssw5c";
    private const string Digits = "0123456789";
    private const string Base32 = "ABCDEFGHIJKLMNOPQRSTUVWXYZ234567";
    private const string Hex = "0123456789abcdef";
    private const string Letters = "abcdefghijklmnopqrstuvwxyz";
    private const string Alphanumeric = HoneytokenValue.Alphabet;

    // A secret rather than a number or a name with one in it.
    private const int LongRun = 16;

    // Of the shortest signature in use, HS256.
    private const int SignatureLength = 43;

    private static readonly TimeSpan TokenLifetime = TimeSpan.FromDays(7);

    private readonly Dictionary<string, string> _filled = new(StringComparer.Ordinal);

    // Those of the filled values that may be any letters and digits.
    private readonly List<string> _secrets = [];

    public string Fill(string text)
    {
        text = PrivateKeyRegex().Replace(text, x => IsSent(x.Value) ? x.Value : Filled(x.Value, PrivateKey));
        text = TokenRegex().Replace(text, x => IsGood(x.Value) ? x.Value : Once(x.Value, Token));
        text = AwsKeyIdRegex().Replace(text, x => Once(x.Value, _ => x.Value[..4] + Pick(Base32, 16)));
        text = AwsSecretRegex()
            .Replace(text, x => Once(x.Value, _ => Secret(Convert.ToBase64String(RandomNumberGenerator.GetBytes(30)))));
        text = UuidRegex()
            .Replace(text, x =>
                IsCounted(x.Value.Replace("-", string.Empty, StringComparison.Ordinal)) ? Once(x.Value, Uuid) : x.Value
            );
        text = RunRegex()
            .Replace(text, x =>
                KnownSequence.Has(x.Value) || x.Length >= LongRun && IsCounted(x.Value)
                    ? Once(x.Value, x.Length >= LongRun ? SameLength : SameForm)
                    : x.Value
            );
        text = NumberRegex().Replace(text, x => Once(x.Value, SameForm));
        text = ConnectionPasswordRegex().Replace(text, x => Once(x.Value, _ => Secret(Pick(Alphanumeric, 16))));
        text = KnownMacRegex().Replace(text, x => Once(x.Value, Mac));
        return NamedSecretRegex()
            .Replace(text, x =>
                x.Groups["before"].Value
                + Once(x.Groups["name"].Value + "=" + x.Groups["value"].Value, _ =>
                    Secret(Pick(Alphanumeric, PasswordRegex().IsMatch(x.Groups["name"].Value) ? 16 : 32))
                )
            );
    }

    // Puts the honeytoken into a secret, one filled here if there is any, wherever that secret is.
    // Without one it goes where a page has a token nobody sees, and into anything but a page not at all.
    public string Plant(List<ResponseHeader> headers, string body, bool html)
    {
        if (honeytoken is null)
            return body;
        var secret = _secrets.Find(x =>
            body.Contains(x, StringComparison.Ordinal)
            || headers.Any(y => y.Value.Contains(x, StringComparison.Ordinal))
        ) ?? SecretRegex().Matches(body).Select(x => x.Value).FirstOrDefault(x => !IsSent(x));
        if (secret is null)
            return html ? Hide(honeytoken, body) : body;

        var planted = honeytoken + Pick(Alphanumeric, Math.Max(0, secret.Length - honeytoken.Length));
        foreach (var header in headers)
            header.Value = header.Value.Replace(secret, planted, StringComparison.Ordinal);
        return body.Replace(secret, planted, StringComparison.Ordinal);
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

    // What is left only the model can write.
    public void EnsureFilled(string text)
    {
        if (LeftoverRegex().Matches(text).FirstOrDefault(x => !IsSent(x.Value)) is { } leftover)
            throw new LlmException(Rejections.Placeholder + leftover.Value);
    }

    private bool IsSent(string value)
    {
        return sent.Contains(value, StringComparison.Ordinal);
    }

    private string Once(string value, Func<string, string> fill)
    {
        return IsSent(value) || honeytoken is not null && value.Contains(honeytoken, StringComparison.Ordinal)
            ? value
            : Filled(value, fill);
    }

    private string Filled(string value, Func<string, string> fill)
    {
        if (!_filled.TryGetValue(value, out var filled))
            _filled[value] = filled = fill(value);
        return filled;
    }

    private string Secret(string value)
    {
        _secrets.Add(value);
        return value;
    }

    private static bool IsGood(string token)
    {
        var parts = token.Split('.');
        return parts.Length == 3
            && parts[2].Length >= SignatureLength
            && Decode(parts[2]) is null
            && Decode(parts[0]) is not null
            && Decode(parts[1]) is { } claims
            && !KnownClaimsRegex().IsMatch(claims)
            && !token.Contains(KnownSignature, StringComparison.Ordinal);
    }

    private static string? Decode(string part)
    {
        try
        {
            var bytes = Base64Url.DecodeFromChars(part);
            using var document = JsonDocument.Parse(bytes);
            return document.RootElement.ValueKind == JsonValueKind.Object ? document.RootElement.GetRawText() : null;
        }
        catch (Exception exception) when (exception is FormatException or JsonException)
        {
            return null;
        }
    }

    private string Token(string _)
    {
        var issued = now.ToUnixTimeSeconds() - Random.Shared.Next(60, 3600);
        var claims =
            $$"""{"sub":"{{Guid.NewGuid()}}","iat":{{issued}},"exp":{{issued + (long)TokenLifetime.TotalSeconds}}}""";
        var signature = new byte[32];
        Random.Shared.NextBytes(signature);
        return string.Join(
            '.',
            Base64Url.EncodeToString("""{"alg":"HS256","typ":"JWT"}"""u8),
            Base64Url.EncodeToString(Encoding.UTF8.GetBytes(claims)),
            Base64Url.EncodeToString(signature)
        );
    }

    private static string PrivateKey(string block)
    {
        var pem = PrivateKeyPem.Create(PrivateKeyRegex().Match(block).Groups["label"].Value);
        return block.Contains('\n') ? pem : pem.Replace("\n", "\\n", StringComparison.Ordinal);
    }

    // The letters past f, which no UUID has, go too.
    private static string Uuid(string value)
    {
        var uuid = Guid.NewGuid().ToString();
        return value.Any(char.IsAsciiLetterUpper) ? uuid.ToUpperInvariant() : uuid;
    }

    private static bool IsCounted(string run)
    {
        return KnownSequence.Has(run) || !KnownSequence.IsAlphabet(run) && NumberRegex().IsMatch(run);
    }

    // Where the letters and the digits stand would give a long value away.
    private string SameLength(string value)
    {
        if (value.All(char.IsAsciiDigit))
            return SameForm(value);
        var hex = value.All(char.IsAsciiHexDigit);
        var lower = hex ? Hex : Letters + Digits;
        var upper = lower.ToUpperInvariant();
        var alphabet =
            !value.Any(char.IsAsciiLetterUpper) ? lower
            : value.Any(char.IsAsciiLetterLower) ? Alphanumeric
            : upper;
        var filled = Pick(alphabet, value.Length);
        return alphabet == Alphanumeric ? Secret(filled) : filled;
    }

    // A number does not start with a zero it did not have.
    private static string SameForm(string value)
    {
        var letters = value.All(x => x == '-' || char.IsAsciiHexDigit(x)) ? "abcdef" : Letters;
        return string.Concat(
            value.Select(
                (x, index) =>
                    char.IsAsciiDigit(x) ? Pick(index == 0 && x != '0' ? Digits[1..] : Digits, 1)
                    : char.IsAsciiLetterUpper(x) ? Pick(letters, 1).ToUpperInvariant()
                    : char.IsAsciiLetterLower(x) ? Pick(letters, 1)
                    : x.ToString()
            )
        );
    }

    private static string Mac(string value)
    {
        // Most of 00:00:xx to 00:25:xx belongs to real vendors.
        var octets = Enumerable
            .Range(0, 4)
            .Select(_ => Pick(Hex, 2))
            .Prepend($"{Random.Shared.Next(0x26):x2}")
            .Prepend("00");
        var mac = string.Join(value[2], octets);
        return value.Any(char.IsAsciiLetterUpper) || !value.Any(char.IsAsciiLetter) ? mac.ToUpperInvariant() : mac;
    }

    private static string Pick(string alphabet, int length)
    {
        return new string(Random.Shared.GetItems<char>(alphabet, length));
    }

    // {"alg": and {"typ": in base64. Other values start with eyJ too, such as Flask sessions, and have no such form to hold them to.
    [GeneratedRegex(@"\beyJ(?:hbGciO|0eXAiO)[A-Za-z0-9_-]+(?:\.{1,3}[A-Za-z0-9_-]*)+", RegexOptions.CultureInvariant)]
    private static partial Regex TokenRegex();

    [GeneratedRegex(
        @"""John Doe""|(?<![0-9])1234567890(?![0-9])",
        RegexOptions.IgnoreCase | RegexOptions.CultureInvariant
    )]
    private static partial Regex KnownClaimsRegex();

    [GeneratedRegex(
        @"(?<![0-9a-z])[0-9a-z]{8}(?:-[0-9a-z]{4}){3}-[0-9a-z]{12}(?![0-9a-z])",
        RegexOptions.IgnoreCase | RegexOptions.CultureInvariant
    )]
    private static partial Regex UuidRegex();

    [GeneratedRegex("[0-9a-z]{6,}", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)]
    private static partial Regex RunRegex();

    // Not 0123456789, a table of digits. Five to seven in order may be chance within a longer number: only on their own.
    [GeneratedRegex(
        "[0-9]*(?:(?<!0)12345678|98765432|87654321)[0-9]*|(?<![0-9])(?:12345(?:67?)?|98765(?:43?)?|(?:7?6)?54321)(?![0-9])",
        RegexOptions.CultureInvariant
    )]
    private static partial Regex NumberRegex();

    [GeneratedRegex(
        @"-----BEGIN (?<label>(?:(?:RSA|OPENSSH|EC) )?PRIVATE KEY)-----.*?-----END \k<label>-----",
        RegexOptions.Singleline | RegexOptions.CultureInvariant
    )]
    private static partial Regex PrivateKeyRegex();

    // The two of the AWS documentation.
    [GeneratedRegex(@"\bA[KS]IA[A-Z0-9]*EXAMPLE[A-Z0-9]*", RegexOptions.CultureInvariant)]
    private static partial Regex AwsKeyIdRegex();

    [GeneratedRegex("wJalrXUtnFEMI[A-Za-z0-9/+]*", RegexOptions.CultureInvariant)]
    private static partial Regex AwsSecretRegex();

    [GeneratedRegex(
        @"(?<=://[^\s:/@""']+:)" + Weak + "[0-9]{0,4}(?=@)",
        RegexOptions.IgnoreCase | RegexOptions.CultureInvariant
    )]
    private static partial Regex ConnectionPasswordRegex();

    [GeneratedRegex(
        @"\b(?:00[:-]11[:-]22[:-]33[:-]44[:-]55|aa[:-]bb[:-]cc[:-]dd[:-]ee[:-]ff)\b",
        RegexOptions.IgnoreCase | RegexOptions.CultureInvariant
    )]
    private static partial Regex KnownMacRegex();

    [GeneratedRegex(@"(?:password|passwd|pass|pwd)$", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)]
    private static partial Regex PasswordRegex();

    [GeneratedRegex(
        @"(?<before>(?<name>[a-z0-9_.-]*(?:password|passwd|pass|pwd|key|token|secret|salt))[""']?\s*[=:]\s*[""']?)(?<value>"
            + Blank
            + "|"
            + Weak
            + "[0-9]{1,4}(?![0-9a-z]))",
        RegexOptions.IgnoreCase | RegexOptions.CultureInvariant
    )]
    private static partial Regex NamedSecretRegex();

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

    [GeneratedRegex(
        Blank
            + "|"
            + KnownSignature
            + @"|lorem ipsum|eyJzdWIiOiIxMjM0NTY3ODkwIiwibmFtZSI6IkpvaG4gRG9lI|\b(?:password|passwd|username|user|login|token|key|session(?: token| id)?|credentials?)\s+example\b|\bexample\s+(?:password|username|user|login|token|key|credentials?)\b",
        RegexOptions.IgnoreCase | RegexOptions.CultureInvariant
    )]
    private static partial Regex LeftoverRegex();
}
