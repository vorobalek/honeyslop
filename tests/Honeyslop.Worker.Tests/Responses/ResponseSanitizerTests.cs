using System.Buffers.Text;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using System.Text.RegularExpressions;
using Honeyslop.Data.Entities;
using Honeyslop.Llm.Exceptions;
using Honeyslop.Worker.Llm;
using Honeyslop.Worker.Responses;
using Honeyslop.Worker.Responses.Internals;

namespace Honeyslop.Worker.Tests.Responses;

[TestClass]
public sealed class ResponseSanitizerTests
{
    private static readonly Entry Asked = new() { Host = "kms.example.test" };
    private static readonly RequestProfile SitePage = new(
        ResponseKind.Site,
        "the page /x of the website kms.example.test, served by nginx/1.18.0",
        "nginx/1.18.0"
    );
    private readonly ResponseSanitizer _sanitizer = new(TimeProvider.System);

    [TestMethod]
    public void Sanitize_DropsTransportAndSecurityHeaders()
    {
        var response = Sanitize(
            200,
            "body",
            ("Content-Length", "10"),
            ("Transfer-Encoding", "chunked"),
            ("Connection", "close"),
            ("Content-Security-Policy", "default-src *"),
            ("Alt-Svc", "h2=\"other.test:443\""),
            ("Refresh", "0; url=https://other.test"),
            ("Date", "Mon, 01 Jan 2001 00:00:00 GMT"),
            ("Server", "nginx/1.18.0"),
            ("Content-Type", "text/html")
        );

        CollectionAssert.AreEquivalent(
            new[] { "Server", "Content-Type" },
            response.Headers.Select(x => x.Name).ToArray()
        );
    }

    [TestMethod]
    public void Sanitize_DropsHeadersThatOnlyRequestsCarry()
    {
        var response = Sanitize(
            200,
            "body",
            ("Host", Asked.Host!),
            ("User-Agent", "Mozilla/5.0"),
            ("Accept", "*/*"),
            ("Referer", "https://kms.example.test/"),
            ("X-Powered-By", "PHP/7.4.3"),
            ("Content-Type", "text/html")
        );

        CollectionAssert.AreEquivalent(
            new[] { "X-Powered-By", "Server", "Content-Type" },
            response.Headers.Select(x => x.Name).ToArray()
        );
    }

    [TestMethod]
    [DataRow("commit a5d4744cc3469ae3ed9d23e55c7f5d0eb6d24a94")]
    [DataRow("Call 1-800-123-4567 or +1 (234) 567-8901")]
    [DataRow("<p>For example, users can sign in with their e-mail.</p>")]
    public void Sanitize_RealisticValues_AreKept(string body)
    {
        Assert.AreEqual(body, Sanitize(200, body, ("Content-Type", "text/html")).Body);
    }

    [TestMethod]
    public void Sanitize_TextualContentTypeWithoutCharset_AddsUtf8()
    {
        var response = Sanitize(200, "{}", ("Content-Type", "application/json"));

        Assert.AreEqual("application/json; charset=utf-8", Header(response, "Content-Type"));
    }

    [TestMethod]
    public void Sanitize_MissingContentType_AddsHtml()
    {
        var response = Sanitize(200, "<html></html>", ("Server", "Apache"));

        Assert.AreEqual("text/html; charset=utf-8", Header(response, "Content-Type"));
    }

    [TestMethod]
    [DataRow("/login", "/login")]
    [DataRow("https://kms.example.test/login", "https://kms.example.test/login")]
    [DataRow("https://other.test/login", "/")]
    [DataRow("//other.test/login", "/")]
    [DataRow("/\\other.test", "/")]
    [DataRow("javascript:alert(1)", "/")]
    public void Sanitize_Location_StaysOnTheSameHost(string location, string expected)
    {
        var response = Sanitize(302, string.Empty, ("Location", location), ("Content-Type", "text/html"));

        Assert.AreEqual(expected, Header(response, "Location"));
    }

    [TestMethod]
    public void Sanitize_SetCookie_DropsDomainAndKeepsEveryCookie()
    {
        var response = Sanitize(
            200,
            string.Empty,
            ("Set-Cookie", "session=abc; Domain=.example.test; Path=/; HttpOnly"),
            ("Set-Cookie", "theme=dark; path=/"),
            ("Content-Type", "text/html")
        );

        var cookies = response.Headers.Where(x => x.Name == "Set-Cookie").Select(x => x.Value).ToArray();
        CollectionAssert.AreEqual(new[] { "session=abc; Path=/; HttpOnly", "theme=dark; path=/" }, cookies);
    }

    [TestMethod]
    public void Sanitize_HeaderValue_DropsControlAndNonAsciiCharacters()
    {
        var response = Sanitize(
            200,
            string.Empty,
            ("X-Powered-By", "PHP/8.1\r\nInjected: yes ✓"),
            ("Content-Type", "text/html")
        );

        Assert.AreEqual("PHP/8.1Injected: yes", Header(response, "X-Powered-By"));
    }

    [TestMethod]
    public void Sanitize_InvalidHeaderName_IsDropped()
    {
        var response = Sanitize(200, string.Empty, ("Bad Header", "x"), ("Content-Type", "text/html"));

        Assert.IsNull(Header(response, "Bad Header"));
    }

    [TestMethod]
    public void Sanitize_DuplicateHeaders_KeepsTheFirst()
    {
        var response = Sanitize(
            200,
            string.Empty,
            ("X-Powered-By", "PHP/7.4.3"),
            ("x-powered-by", "ASP.NET"),
            ("Content-Type", "text/html")
        );

        Assert.AreEqual("PHP/7.4.3", Header(response, "X-Powered-By"));
        Assert.AreEqual(
            1,
            response.Headers.Count(x => x.Name.Equals("X-Powered-By", StringComparison.OrdinalIgnoreCase))
        );
    }

    [TestMethod]
    [DataRow(101, 200)]
    [DataRow(99, 200)]
    [DataRow(700, 200)]
    [DataRow(418, 418)]
    public void Sanitize_Status_IsKeptInRange(int status, int expected)
    {
        var response = Sanitize(status, "x", ("Content-Type", "text/plain"));

        Assert.AreEqual(expected, response.Status);
    }

    [TestMethod]
    public void Sanitize_NoContent_DropsBody()
    {
        var response = Sanitize(204, "should not be sent");

        Assert.AreEqual(string.Empty, response.Body);
    }

    [TestMethod]
    public void Sanitize_BodyWithOnlyEscapedLineBreaks_IsUnescaped()
    {
        var response = Sanitize(200, "DB_HOST=db\\nDB_PASS=\\$2y$10$abc\\n\\tindented");

        Assert.AreEqual("DB_HOST=db\nDB_PASS=$2y$10$abc\n\tindented", response.Body);
    }

    [TestMethod]
    public void Sanitize_BodyWithRealLineBreaks_KeepsLiteralBackslashN()
    {
        var response = Sanitize(200, "printf(\"done\\n\");\nreturn 0;");

        Assert.AreEqual("printf(\"done\\n\");\nreturn 0;", response.Body);
    }

    [TestMethod]
    public void Sanitize_Body_DropsNulCharacters()
    {
        var response = Sanitize(200, "a\0b");

        Assert.AreEqual("ab", response.Body);
    }

    [TestMethod]
    public void Sanitize_Html_LoadsEverythingFromTheOwnHost()
    {
        var response = Sanitize(
            200,
            """<link href="https://cdn.jsdelivr.net/css/site.css"><script src="//cdn.jsdelivr.net/js/app.js"></script><a href="https://kms.example.test/login">in</a><img src="https://img.imgur.net"><style>body{background:url('https://img.imgur.net/bg.png')}</style><meta http-equiv="refresh" content="0; url=https://other-site.net/next">""",
            ("Content-Type", "text/html")
        );

        Assert.AreEqual(
            """<link href="/css/site.css"><script src="/js/app.js"></script><a href="https://kms.example.test/login">in</a><img src="/"><style>body{background:url('/bg.png')}</style><meta http-equiv="refresh" content="0; url=/next">""",
            response.Body
        );
    }

    [TestMethod]
    public void Sanitize_NotHtml_KeepsForeignUrls()
    {
        var response = Sanitize(
            200,
            "[remote \"origin\"]\n\turl = https://gitlab.other-site.net/web/shop.git",
            ("Content-Type", "text/plain")
        );

        StringAssert.Contains(response.Body, "url = https://gitlab.other-site.net/web/shop.git");
    }

    [TestMethod]
    public void Sanitize_ReservedNames_BecomeTheHost()
    {
        var response = _sanitizer.Sanitize(
            new GeneratedResponse(
                200,
                [],
                "MAIL_FROM=noreply@example.com\nAPI=https://api.example.org/v1\nGIT=gitlab.northwind.test\nPEER=198.51.100.23"
            ),
            new Entry { Host = "shop.ru:8080" },
            AnswerPolicy.For(SitePage with { Refusable = true }, false, true)
        );

        Assert.AreEqual(
            "MAIL_FROM=noreply@shop.ru\nAPI=https://shop.ru/v1\nGIT=shop.ru\nPEER=198.51.100.23",
            response.Body
        );
    }

    [TestMethod]
    public void Sanitize_ReservedNamesOnAnAddress_BecomeLocal()
    {
        var response = _sanitizer.Sanitize(
            new GeneratedResponse(200, [], "admin@northwind.test from 203.0.113.9"),
            new Entry { Host = "85.10.202.87" },
            AnswerPolicy.For(SitePage with { Refusable = true }, false, true)
        );

        Assert.AreEqual("admin@localhost from 85.10.202.87", response.Body);
    }

    [TestMethod]
    [DataRow("<p>Lorem ipsum dolor sit amet</p>")]
    [DataRow("<!-- this honeypot page was generated -->")]
    [DataRow("This file contains sensitive AWS credentials and should never be exposed publicly.")]
    [DataRow("As an AI language model I cannot")]
    [DataRow("This server is vulnerable to path traversal.")]
    [DataRow("Note: This is a demonstration server. No real data is stored.")]
    [DataRow("Do not attempt to access sensitive files directly.")]
    [DataRow("These are dummy credentials for testing purposes.")]
    [DataRow("<label>your-name-here</label>")]
    [DataRow("signature: SflKxwRJSMeKKF2QT4fwpMeJf36POk6yJV_adQssw5c")]
    [DataRow("eyJzdWIiOiIxMjM0NTY3ODkwIiwibmFtZSI6IkpvaG4gRG9lIiwiaWF0IjoxNTE2MjM5MDIyfQ")]
    [DataRow("<td>Password Example</td>")]
    [DataRow("<p>Example user: admin</p>")]
    public void Sanitize_PlaceholderOrGiveaway_IsRefused(string body)
    {
        Assert.ThrowsExactly<LlmException>(() => Sanitize(200, body, ("Content-Type", "text/html")));
    }

    [TestMethod]
    [DataRow("session_id=a1b2c3d4e5f6a7b8;", "^session_id=[0-9a-f]{16};$")]
    [DataRow("ID A1B2C3D4E5G6", "^ID [A-Z][0-9][A-Z][0-9][A-Z][0-9][A-Z][0-9][A-Z][0-9][A-Z][0-9]$")]
    [DataRow(
        "id: a1b2c3d4-e5f6-7890-abcd-ef1234567890",
        "^id: [0-9a-f]{8}-[0-9a-f]{4}-[0-9a-f]{4}-[0-9a-f]{4}-[0-9a-f]{12}$"
    )]
    [DataRow("Serial: SN1234567890", "^Serial: SN[1-9][0-9]{9}$")]
    [DataRow("{\"uptime\": 123456, \"status\": \"running\"}", "^{\"uptime\": [1-9][0-9]{5}, \"status\": \"running\"}$")]
    [DataRow("Order #12345", "^Order #[1-9][0-9]{4}$")]
    [DataRow("SN1234567", "^SN[1-9][0-9]{6}$")]
    [DataRow("pin 654321", "^pin [1-9][0-9]{5}$")]
    [DataRow("id=98765", "^id=[1-9][0-9]{4}$")]
    [DataRow("MAC 00:11:22:33:44:55", "^MAC 00:[0-2][0-9A-F](?::[0-9A-F]{2}){4}$")]
    [DataRow("MAC aa-bb-cc-dd-ee-ff", "^MAC 00-[0-2][0-9a-f](?:-[0-9a-f]{2}){4}$")]
    [DataRow("API_KEY=your_api_key_here", "^API_KEY=[A-Za-z0-9]{32}$")]
    [DataRow("aws_access_key_id = AKIAIOSFODNN7EXAMPLE", "^aws_access_key_id = AKIA[A-Z2-7]{16}$")]
    [DataRow("secret = wJalrXUtnFEMI/K7MDENG/bPxRfiCYEXAMPLEKEY2", "^secret = [A-Za-z0-9/+]{40}$")]
    [DataRow(
        "id: 1a2b3c4d-5e6f-7g8h-9i0j-1k2l3m4n5o6p",
        "^id: [0-9a-f]{8}-[0-9a-f]{4}-[0-9a-f]{4}-[0-9a-f]{4}-[0-9a-f]{12}$"
    )]
    [DataRow("define('NONCE_KEY', 'a8b9c0d1e2f3g4h5i6j7k8l9m0n1o2');", "^define\\('NONCE_KEY', '[a-z0-9]{30}'\\);$")]
    [DataRow("SESSION_SECRET=9f8e7d6c5b4a3e2f1d0c9b8a7e6f5d4c", "^SESSION_SECRET=[0-9a-f]{32}$")]
    [DataRow("client_secret: xY7k9m2n4q6r8s0t2u4v6w8x0z2a4b", "^client_secret: [A-Za-z0-9]{30}$")]
    [DataRow("API_KEY=abc123def456ghi789jkl0", "^API_KEY=[a-z0-9]{22}$")]
    [DataRow("sk_prod_abc123xyz789", "^sk_prod_(?:[a-z]{3}[0-9]{3}){2}$")]
    [DataRow("KEY=abcd1234efgh5678ijkl9012mno", "^KEY=[a-z0-9]{27}$")]
    [DataRow("AWS_SECRET_KEY=1234567890abcdef1234567890abcdef", "^AWS_SECRET_KEY=[0-9a-f]{32}$")]
    [DataRow("client_id: 12345678901234567890", "^client_id: [1-9][0-9]{19}$")]
    [DataRow("MAILER_PASSWORD=mailpass987654321", "^MAILER_PASSWORD=[a-z0-9]{17}$")]
    [DataRow(
        "DATABASE_URL=postgresql://user:secret123@db:5432/app",
        "^DATABASE_URL=postgresql://user:[A-Za-z0-9]{16}@db:5432/app$"
    )]
    [DataRow("DB_PASSWORD=password123", "^DB_PASSWORD=[A-Za-z0-9]{16}$")]
    [DataRow("{\"password\": \"<placeholder>\"}", "^{\"password\": \"[A-Za-z0-9]{16}\"}$")]
    public void Sanitize_KnownPlaceholder_BecomesARandomValueOfItsForm(string body, string expected)
    {
        var first = Sanitize(200, body).Body;

        StringAssert.Matches(first, new Regex(expected));
        Assert.AreNotEqual(body, first);
        Assert.AreNotEqual(first, Sanitize(200, body).Body);
    }

    [TestMethod]
    [DataRow(
        "eyJhbGciOiJIUzI1NiIsInR5cCI6IkpXVCJ9.eyJzdWIiOiIxMjM0NTY3ODkwIiwibmFtZSI6IkpvaG4gRG9lIiwiaWF0IjoxNTE2MjM5MDIyfQ.SflKxwRJSMeKKF2QT4fwpMeJf36POk6yJV_adQssw5c"
    )]
    [DataRow("eyJhbGciOiJIUzI1NiIsInR5cCI6IkpXVCJ9.eyJzdWIiOiJhZG1pbiIsImlhd.c2lnbmF0dXJl")]
    [DataRow("eyJhbGciOiJIUzI1NiIsInR5cCI6IkpXVCJ9...")]
    [DataRow("eyJhbGciOiJIUzI1NiIsInR5cCI6IkpXVCJ9.eyJzdWIiOiJvcGVyYXRvciJ9.abc123def456ghi789jkl012mno")]
    [DataRow(
        "eyJhbGciOiJIUzI1NiIsInR5cCI6IkpXVCJ9.eyJ1c2VybmFtZSI6InVzZXIiLCJleHAiOjE3MTkzMDMwMjJ9.eyJhbGciOiJIUzI1NiIsInR5cCI6IkpXVCJ9.eyJ1c2VybmFtZSI6InVzZXIiLCJleHAiOjE3MTkzMDMwMjJ9"
    )]
    public void Sanitize_SampleOrBrokenToken_BecomesAFreshOneEverywhere(string token)
    {
        var response = Sanitize(
            200,
            $"{{\"token\":\"{token}\",\"again\":\"{token}\"}}",
            ("Content-Type", "application/json"),
            ("Set-Cookie", $"jwt={token}; Path=/")
        );

        using var body = JsonDocument.Parse(response.Body);
        var fresh = body.RootElement.GetProperty("token").GetString()!;
        Assert.AreEqual(fresh, body.RootElement.GetProperty("again").GetString());
        Assert.AreEqual($"jwt={fresh}; Path=/", Header(response, "Set-Cookie"));
        var parts = fresh.Split('.');
        Assert.HasCount(3, parts);
        using var claims = JsonDocument.Parse(Base64Url.DecodeFromChars(parts[1]));
        Assert.IsTrue(Guid.TryParse(claims.RootElement.GetProperty("sub").GetString(), out _));
        var now = DateTimeOffset.UtcNow.ToUnixTimeSeconds();
        Assert.IsLessThan(now, claims.RootElement.GetProperty("iat").GetInt64());
        Assert.IsGreaterThan(now, claims.RootElement.GetProperty("exp").GetInt64());
    }

    [TestMethod]
    [DataRow(
        "eyJhbGciOiJIUzI1NiIsInR5cCI6IkpXVCJ9.eyJzdWIiOiJvcGVyYXRvciIsImlhdCI6MTc2MDAwMDAwMH0.k3J9vQm1Zx7Lr0TtYb2NcW8sUeHfGd5aPqRiOoKjMnE"
    )]
    [DataRow("var hex='0123456789abcdef', b64='ABCDEFGHIJKLMNOPQRSTUVWXYZabcdefghijklmnopqrstuvwxyz0123456789+/';")]
    [DataRow(
        "<label>Password</label><input type=\"password\" name=\"password\"><h1>h1</h1> utf8mb4 {\"password\": \"Password\"}"
    )]
    [DataRow("Policy: https://kms.example.test/vulnerability-disclosure")]
    [DataRow("session=eyJfcGVybWFuZW50Ijp0cnVlfQ.ZK3aQw.dGhpc2lzYXNpZ25hdHVyZQ")]
    [DataRow("key 0f3ed96c1b7a49281e06f5a4d8c271b0, order 91827364550, monkey=banana")]
    [DataRow("port 1234, size 8123456, id 1234560, digits 0123456")]
    public void Sanitize_SpecificValues_AreKept(string body)
    {
        Assert.AreEqual(body, Sanitize(200, body).Body);
    }

    [TestMethod]
    [DataRow("OPENSSH PRIVATE KEY", false)]
    [DataRow("RSA PRIVATE KEY", false)]
    [DataRow("EC PRIVATE KEY", false)]
    [DataRow("PRIVATE KEY", true)]
    public void Sanitize_PrivateKey_BecomesARealOne(string label, bool inJson)
    {
        var block = string.Join(
            inJson ? "\\n" : "\n",
            $"-----BEGIN {label}-----",
            "Proc-Type: 4,ENCRYPTED",
            "MIIEvQIBADANBgkqhkiG9w0BAQEFAASC",
            "0000000000000000",
            $"-----END {label}-----"
        );
        var body = inJson
            ? $$"""
                {
                  "private_key": "{{block}}"
                }
                """
            : block + "\n";

        var response = Sanitize(200, body).Body;

        var pem = inJson ? JsonDocument.Parse(response).RootElement.GetProperty("private_key").GetString()! : response;
        Assert.DoesNotContain("0000000000000000", pem);
        if (label.StartsWith("OPENSSH", StringComparison.Ordinal))
        {
            var bytes = Convert.FromBase64String(string.Concat(pem.Split('\n').Where(x => !x.StartsWith('-'))));
            StringAssert.StartsWith(Encoding.ASCII.GetString(bytes), "openssh-key-v1\0");
            return;
        }

        using AsymmetricAlgorithm key = label.StartsWith("EC", StringComparison.Ordinal)
            ? ECDsa.Create()
            : RSA.Create();
        key.ImportFromPem(pem);
    }

    [TestMethod]
    public void Sanitize_ValueTheOwnerAskedFor_IsKept()
    {
        var entry = new Entry { Host = Asked.Host, Guidance = "An .env with API_KEY=abc123def456" };

        Assert.AreEqual(
            "API_KEY=abc123def456",
            _sanitizer
                .Sanitize(
                    new GeneratedResponse(200, [], "API_KEY=abc123def456"),
                    entry,
                    AnswerPolicy.For(SitePage, true, true)
                )
                .Body
        );
    }

    [TestMethod]
    public void Sanitize_SecretsWithOnePlaceholder_DifferByTheirName()
    {
        var lines = Sanitize(200, "API_KEY=your_key_here\nAPP_KEY=your_key_here\nAPI_KEY=your_key_here")
            .Body.Split('\n');

        Assert.AreEqual(lines[0], lines[2]);
        Assert.AreNotEqual(lines[0]["API_KEY=".Length..], lines[1]["APP_KEY=".Length..]);
    }

    [TestMethod]
    public void Sanitize_Server_IsTheOneTheProfileNames()
    {
        var boa = _sanitizer.Sanitize(
            new GeneratedResponse(200, [new ResponseHeader { Name = "Server", Value = "phpMyAdmin 4.9.12" }], "ok"),
            Asked,
            AnswerPolicy.For(
                new RequestProfile(ResponseKind.App, "router", "Boa/0.94.14rc21") with
                {
                    Refusable = true,
                },
                false,
                true
            )
        );
        var none = _sanitizer.Sanitize(
            new GeneratedResponse(
                200,
                [new ResponseHeader { Name = "Server", Value = "Spring Boot Actuator/2.7.12" }],
                "{}"
            ),
            Asked,
            AnswerPolicy.For(
                new RequestProfile(ResponseKind.Api, "Spring Boot Actuator", string.Empty) with
                {
                    Refusable = true,
                },
                false,
                true
            )
        );

        Assert.AreEqual("Boa/0.94.14rc21", boa.Headers.Single(x => x.Name == "Server").Value);
        Assert.IsFalse(none.Headers.Any(x => x.Name.Equals("Server", StringComparison.OrdinalIgnoreCase)));
    }

    [TestMethod]
    [DataRow(401)]
    [DataRow(403)]
    [DataRow(404)]
    public void Sanitize_RefusalWhereItMayNotRefuse_IsRefused(int status)
    {
        Assert.ThrowsExactly<LlmException>(() =>
            _sanitizer.Sanitize(
                new GeneratedResponse(status, [], "Forbidden"),
                Asked,
                AnswerPolicy.For(
                    new RequestProfile(ResponseKind.File, "x", "nginx/1.18.0") with
                    {
                        Refusable = false,
                    },
                    false,
                    true
                )
            )
        );
    }

    [TestMethod]
    public void Sanitize_RefusalWhereItMayRefuse_IsKept()
    {
        var response = _sanitizer.Sanitize(
            new GeneratedResponse(404, [], "Not Found"),
            Asked,
            AnswerPolicy.For(SitePage with { Refusable = true }, false, true)
        );

        Assert.AreEqual(404, response.Status);
    }

    [TestMethod]
    [DataRow("/run?cmd=echo%201234567890", null, "1234567890")]
    [DataRow("/run", "id=a1b2c3d4e5f6", "a1b2c3d4e5f6")]
    [DataRow("/run", "text=lorem ipsum", "lorem ipsum")]
    public void Sanitize_KnownValueTheClientSent_IsEchoedAsItWas(string target, string? body, string value)
    {
        var entry = new Entry
        {
            Host = Asked.Host,
            Target = target,
            RequestBody = body,
        };

        var response = _sanitizer.Sanitize(
            new GeneratedResponse(200, [], value),
            entry,
            AnswerPolicy.For(SitePage, false, true)
        );

        Assert.AreEqual(value, response.Body);
    }

    [TestMethod]
    [DataRow("DB_PASSWORD=k7Rw2mXq")]
    [DataRow("token: 1a2b3c4d5e6fk7Rw2mXq")]
    public void Sanitize_HoneytokenWritten_KeepsTheResponse(string body)
    {
        var response = Bait(body);

        Assert.AreEqual(body, response.Body);
        Assert.AreEqual("k7Rw2mXq", response.Honeytoken);
    }

    [TestMethod]
    [DataRow("DB_PASSWORD=secret123\nAGAIN_PASSWORD=x", "^DB_PASSWORD=k7Rw2mXq[A-Za-z0-9]{8}\nAGAIN_PASSWORD=x$")]
    [DataRow("API_KEY=your_api_key_here", "^API_KEY=k7Rw2mXq[A-Za-z0-9]{24}$")]
    [DataRow("mysql://app:password@db/app", "^mysql://app:k7Rw2mXq[A-Za-z0-9]{8}@db/app$")]
    [DataRow("DB_PASSWORD=Vb82kQpz41", "^DB_PASSWORD=k7Rw2mXq[A-Za-z0-9]{2}$")]
    [DataRow("define('DB_PASSWORD', 'Vb82kQpz41');", @"^define\('DB_PASSWORD', 'k7Rw2mXq[A-Za-z0-9]{2}'\);$")]
    [DataRow("<password>Vb82kQpz41</password>", "^<password>k7Rw2mXq[A-Za-z0-9]{2}</password>$")]
    [DataRow(
        "<input name=\"csrf_token\" value=\"9f3c1be07d2a\">",
        "^<input name=\"csrf_token\" value=\"k7Rw2mXq[A-Za-z0-9]{4}\">$"
    )]
    [DataRow("postgres://app:Vb82kQpz41@db/app", "^postgres://app:k7Rw2mXq[A-Za-z0-9]{2}@db/app$")]
    public void Sanitize_HoneytokenLeftOut_GoesIntoASecret(string body, string expected)
    {
        var response = Bait(body);

        StringAssert.Matches(response.Body, new Regex(expected));
        Assert.AreEqual("k7Rw2mXq", response.Honeytoken);
    }

    [TestMethod]
    public void Sanitize_HoneytokenLeftOut_ReplacesTheSecretEverywhere()
    {
        var response = Bait("A_PASSWORD=Vb82kQpz41\nB_PASSWORD=Vb82kQpz41");

        var values = response.Body.Split('\n').Select(x => x.Split('=')[1]).ToArray();
        Assert.AreEqual(values[0], values[1]);
        StringAssert.StartsWith(values[0], "k7Rw2mXq");
    }

    [TestMethod]
    [DataRow("<h1>Welcome</h1><label>Password: required</label>")]
    [DataRow("key: sent1234value")]
    public void Sanitize_NoPlaceForTheHoneytoken_IsTurnedDownUnlessItIsTheLastAttempt(string body)
    {
        var exception = Assert.ThrowsExactly<LlmException>(() => Bait(body));
        var last = Bait(body, false);

        StringAssert.StartsWith(exception.Message, Rejections.NoHoneytoken);
        Assert.AreEqual(body, last.Body);
        Assert.IsNull(last.Honeytoken);
    }

    [TestMethod]
    [DataRow(
        "<form action=\"/find\"></form><form method='post' action=\"/a>b\"><input></form>",
        "<form action=\"/find\"></form><form method='post' action=\"/a>b\">\n<input type=\"hidden\" name=\"csrf_token\" value=\"k7Rw2mXq\"><input></form>"
    )]
    [DataRow(
        "<form action=\"/find\"></form>",
        "<form action=\"/find\">\n<input type=\"hidden\" name=\"csrf_token\" value=\"k7Rw2mXq\"></form>"
    )]
    [DataRow(
        "<form method=\"post\"><input type=\"hidden\" name=\"_wpnonce\" value=\"\"></form>",
        "<form method=\"post\"><input type=\"hidden\" name=\"_wpnonce\" value=\"k7Rw2mXq\"></form>"
    )]
    [DataRow(
        "<head><title>Shop</title></head><p>Hi</p>",
        "<head><title>Shop</title><meta name=\"csrf-token\" content=\"k7Rw2mXq\">\n</head><p>Hi</p>"
    )]
    public void Sanitize_HoneytokenLeftOutOfAPage_IsHiddenThere(string body, string expected)
    {
        var response = Bait(body, contentType: "text/html");

        Assert.AreEqual(expected, response.Body);
        Assert.AreEqual("k7Rw2mXq", response.Honeytoken);
    }

    [TestMethod]
    public void Sanitize_HoneytokenLeftOutOfAFileWithMarkup_IsNotHiddenThere()
    {
        Assert.ThrowsExactly<LlmException>(() => Bait("<form method=\"post\"></form>"));
    }

    [TestMethod]
    public void Sanitize_NoBodyAllowed_DoesNotAskForTheHoneytoken()
    {
        Assert.IsNull(Bait("ignored", status: 204).Honeytoken);
    }

    private GeneratedResponse Bait(
        string body,
        bool required = true,
        int status = 200,
        string contentType = "text/plain"
    )
    {
        return _sanitizer.Sanitize(
            new GeneratedResponse(status, [new ResponseHeader { Name = "Content-Type", Value = contentType }], body),
            new Entry { Host = Asked.Host, RequestBody = "q=sent1234value" },
            AnswerPolicy.For(SitePage with { Refusable = true }, false, true),
            new Bait("k7Rw2mXq", required)
        );
    }

    private GeneratedResponse Sanitize(int status, string body, params (string Name, string Value)[] headers)
    {
        return _sanitizer.Sanitize(
            new GeneratedResponse(
                status,
                [.. headers.Select(x => new ResponseHeader { Name = x.Name, Value = x.Value })],
                body
            ),
            Asked,
            AnswerPolicy.For(SitePage with { Refusable = true }, false, true)
        );
    }

    private static string? Header(GeneratedResponse response, string name)
    {
        return response.Headers.FirstOrDefault(x => x.Name.Equals(name, StringComparison.OrdinalIgnoreCase))?.Value;
    }
}
