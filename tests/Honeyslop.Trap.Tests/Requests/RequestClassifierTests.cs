using Honeyslop.Data.Contracts;
using Honeyslop.Data.Requests;
using Honeyslop.Trap.Requests.Internals;

namespace Honeyslop.Trap.Tests.Requests;

[TestClass]
public sealed class RequestClassifierTests
{
    private readonly RequestClassifier _classifier = new(TestOptions.Trap(x => x.Requests.MaxTargetLength = 64));

    [TestMethod]
    [DataRow("/favicon.ico")]
    [DataRow("/images/logo.PNG")]
    [DataRow("/backup.tar.gz")]
    [DataRow("/report.pdf?download=1")]
    [DataRow("/fonts/inter.woff2")]
    [DataRow("/favicon%2Eico")]
    [DataRow("/db/site.sqlite3")]
    [DataRow("/a/.png")]
    [DataRow("/logo.png%20")]
    [DataRow("/logo.png#x")]
    public void Classify_BinaryFile_ReturnsStaticFile(string target)
    {
        var classification = _classifier.Classify("GET", target, HoneyslopSettings.Default);

        Assert.AreEqual(ClassificationKind.StaticFile, classification.Kind);
    }

    [TestMethod]
    [DataRow("/")]
    [DataRow("/.env")]
    [DataRow("/.git/config")]
    [DataRow("/wp-login.php")]
    [DataRow("/api/v1/users")]
    [DataRow("/backup.sql")]
    [DataRow("/config.json?logo=a.png")]
    [DataRow("/cgi-bin/")]
    [DataRow("/logo.png/")]
    [DataRow("/logo.png/edit")]
    [DataRow("/logo.png.")]
    [DataRow("/logo.pngx")]
    [DataRow("/png")]
    public void Classify_TextualPath_ReturnsGenerate(string target)
    {
        var classification = _classifier.Classify("GET", target, HoneyslopSettings.Default);

        Assert.AreEqual(ClassificationKind.Generate, classification.Kind);
    }

    [TestMethod]
    public void Classify_Head_IsGeneratedAsGet()
    {
        var classification = _classifier.Classify("HEAD", "/admin", HoneyslopSettings.Default);

        Assert.AreEqual(new Classification(ClassificationKind.Generate, "GET"), classification);
    }

    [TestMethod]
    [DataRow("post", "POST")]
    [DataRow("PUT", "PUT")]
    [DataRow("PATCH", "PATCH")]
    [DataRow("DELETE", "DELETE")]
    public void Classify_BodyMethods_AreGeneratedWithTheirOwnKey(string method, string expected)
    {
        var classification = _classifier.Classify(method, "/api/login", HoneyslopSettings.Default);

        Assert.AreEqual(new Classification(ClassificationKind.Generate, expected), classification);
    }

    [TestMethod]
    [DataRow("CONNECT")]
    [DataRow("OPTIONS")]
    [DataRow("TRACE")]
    [DataRow("NSJV")]
    public void Classify_OtherMethods_ReturnsMethodNotAllowed(string method)
    {
        var classification = _classifier.Classify(method, "/", HoneyslopSettings.Default);

        Assert.AreEqual(ClassificationKind.MethodNotAllowed, classification.Kind);
    }

    [TestMethod]
    public void Classify_LongTarget_ReturnsUriTooLong()
    {
        var classification = _classifier.Classify("GET", "/" + new string('a', 64), HoneyslopSettings.Default);

        Assert.AreEqual(ClassificationKind.UriTooLong, classification.Kind);
    }

    [TestMethod]
    [DataRow("http://example.test/")]
    [DataRow("*")]
    [DataRow("")]
    public void Classify_NonOriginForm_ReturnsBadRequest(string target)
    {
        var classification = _classifier.Classify("GET", target, HoneyslopSettings.Default);

        Assert.AreEqual(ClassificationKind.BadRequest, classification.Kind);
    }

    [TestMethod]
    [DataRow(64, 64)]
    [DataRow(100000, 2048)]
    public void Apply_CapsTheTargetLengthAtWhatAnEntryCanHold(int configured, int expected)
    {
        var rules = new RequestRules();

        rules.Apply(configured, null, null);

        Assert.AreEqual(expected, rules.MaxTargetLength);
        Assert.AreSame(StaticFileExtensions.Default, rules.StaticExtensions);
        Assert.IsNull(rules.StaticPattern);
    }

    [TestMethod]
    public void Classify_ConfiguredExtensions_ReplaceDefaults()
    {
        var classifier = new RequestClassifier(TestOptions.Trap(x => x.Requests.Apply(1024, ".txt, LOG", " ")));

        Assert.AreEqual(ClassificationKind.StaticFile, KindOf(classifier, "/robots.txt"));
        Assert.AreEqual(ClassificationKind.StaticFile, KindOf(classifier, "/error.log"));
        Assert.AreEqual(ClassificationKind.Generate, KindOf(classifier, "/favicon.ico"));
    }

    [TestMethod]
    public void Classify_ExtensionsOfTheSettings_WinOverTheEnvironment()
    {
        var classifier = new RequestClassifier(TestOptions.Trap(x => x.Requests.Apply(1024, "txt", null)));
        var settings = HoneyslopSettings.Default with
        {
            StaticExtensions = "php, js"
        };

        Assert.AreEqual(ClassificationKind.StaticFile, KindOf(classifier, "/index.PHP?a=1", settings));
        Assert.AreEqual(ClassificationKind.Generate, KindOf(classifier, "/robots.txt", settings));
        Assert.AreEqual(ClassificationKind.StaticFile, KindOf(classifier, "/robots.txt"));
    }

    [TestMethod]
    public void Classify_Pattern_ReplacesTheExtensionsAndSeesTheDecodedPathOnly()
    {
        var classifier = new RequestClassifier(TestOptions.Trap(x => x.Requests.Apply(1024, "ico", @"\.txt$")));
        var settings = HoneyslopSettings.Default with
        {
            StaticExtensions = "log",
            StaticPattern = "^/assets/"
        };

        Assert.AreEqual(ClassificationKind.StaticFile, KindOf(classifier, "/robots.TXT"));
        Assert.AreEqual(ClassificationKind.Generate, KindOf(classifier, "/favicon.ico"));
        Assert.AreEqual(ClassificationKind.StaticFile, KindOf(classifier, "/%61ssets/app?x=1", settings));
        Assert.AreEqual(ClassificationKind.Generate, KindOf(classifier, "/robots.txt?a=/assets/", settings));
        Assert.AreEqual(ClassificationKind.Generate, KindOf(classifier, "/error.log", settings));
    }

    [TestMethod]
    public void Classify_BrokenPatternOfTheSettings_FallsBackToTheExtensions()
    {
        var settings = HoneyslopSettings.Default with
        {
            StaticPattern = "("
        };

        Assert.AreEqual(ClassificationKind.StaticFile, KindOf(_classifier, "/favicon.ico", settings));
        Assert.AreEqual(ClassificationKind.Generate, KindOf(_classifier, "/", settings));
    }

    [TestMethod]
    [DataRow("(")]
    [DataRow("^(?!/api)")]
    public void Apply_WrongPattern_Throws(string pattern)
    {
        Assert.ThrowsExactly<InvalidOperationException>(() => new RequestRules().Apply(1024, null, pattern));
    }

    private static ClassificationKind KindOf(RequestClassifier classifier, string target, HoneyslopSettings? settings = null)
    {
        return classifier.Classify("GET", target, settings ?? HoneyslopSettings.Default).Kind;
    }
}