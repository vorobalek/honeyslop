using System.Text;
using Honeyslop.Data.Honeytokens;

namespace Honeyslop.Data.Tests;

[TestClass]
public sealed class ReadableTextTests
{
    private const string Value = "p@ss/w0rd+1";
    private static readonly string Token =
        $"{Url("""{"alg":"HS256"}""")}.{Url($$"""{"sub":"root","key":"{{Value}}"}""")}.c2ln";

    [TestMethod]
    public void Find_PlainValue_IsWhereItIs()
    {
        var match = new ReadableText($"a\r\nb={Value};").Find(Value).Single();

        Assert.AreEqual((5, 16), (match.From, match.To));
        Assert.IsEmpty(match.Encodings);
        Assert.IsNull(match.Decoded);
    }

    [TestMethod]
    [DataRow("k=p%40ss%2Fw0rd%2B1&x", "p%40ss%2Fw0rd%2B1", TextEncodingKind.Url)]
    [DataRow("""{"k":"p@ss\/w0rd\u002b1"}""", """p@ss\/w0rd\u002b1""", TextEncodingKind.Json)]
    public void Find_EscapedValue_CoversTheEscapes(string text, string covered, TextEncodingKind encoding)
    {
        var match = new ReadableText(text).Find(Value).Single();

        Assert.AreEqual(covered, text[match.From..match.To]);
        CollectionAssert.AreEqual(new[] { encoding }, match.Encodings);
    }

    [TestMethod]
    public void Find_InBase64_CoversAllOfItAndTellsWhatItSays()
    {
        var encoded = Convert.ToBase64String(Encoding.UTF8.GetBytes($"root:{Value}"));
        var text = $"session={encoded}; a=1";

        var match = new ReadableText(text).Find(Value).Single();

        Assert.AreEqual(encoded, text[match.From..match.To]);
        CollectionAssert.AreEqual(new[] { TextEncodingKind.Base64 }, match.Encodings);
        Assert.AreEqual($"root:{Value}", match.Decoded);
    }

    [TestMethod]
    public void Find_InAJwt_CoversItsPayload()
    {
        var match = new ReadableText($"Bearer {Token}").Find(Value).Single();

        Assert.AreEqual(Token.Split('.')[1], $"Bearer {Token}"[match.From..match.To]);
        CollectionAssert.AreEqual(new[] { TextEncodingKind.Jwt }, match.Encodings);
    }

    [TestMethod]
    public void Find_OneEncodingInAnother_NamesThemOutermostFirst()
    {
        var text = Uri.EscapeDataString(
            Convert.ToBase64String(Encoding.UTF8.GetBytes($$"""{"token":"{{Token}}"}""")) + "=="
        );

        var match = new ReadableText(text).Find(Value).Single();

        CollectionAssert.AreEqual(new[] { TextEncodingKind.Base64, TextEncodingKind.Jwt }, match.Encodings);
    }

    [TestMethod]
    public void Decoded_ListsWhatIsUnreadableOtherwise()
    {
        var decoded = new ReadableText($"a={Token}&b=%41").Decoded;

        CollectionAssert.AreEqual(
            new[] { $"a={Token}&b=A", """{"alg":"HS256"}""", $$"""{"sub":"root","key":"{{Value}}"}""" },
            decoded.Select(x => x.Text).ToArray()
        );
    }

    [TestMethod]
    [DataRow(
        "Mozilla/5.0 (Windows NT 10.0; Win64; x64) AppleWebKit/537.36 (KHTML, like Gecko) Chrome/120.0.0.0 Safari/537.36"
    )]
    [DataRow("application/x-www-form-urlencoded")]
    [DataRow("text/html,application/xhtml+xml,application/xml;q=0.9")]
    [DataRow("d41d8cd98f00b204e9800998ecf8427e")]
    [DataRow("/vendor/phpunit/phpunit/src/Util/PHP/eval-stdin.php")]
    [DataRow("%zz%4 100% \\")]
    public void Decoded_OrdinaryText_HasNothing(string text)
    {
        Assert.IsEmpty(new ReadableText(text).Decoded);
    }

    [TestMethod]
    [Timeout(5000)]
    public void Find_BodyMadeToBeDecodedForever_Ends()
    {
        var body = "%25" + new string('A', 100);
        while (body.Length < 65536)
            body = Convert.ToBase64String(Encoding.UTF8.GetBytes(body + "%25\\u0041 " + body));

        Assert.IsEmpty(new ReadableText(body[..65536]).Find("absent-value"));
    }

    private static string Url(string text)
    {
        return Convert.ToBase64String(Encoding.UTF8.GetBytes(text)).TrimEnd('=').Replace('+', '-').Replace('/', '_');
    }
}
