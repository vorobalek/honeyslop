using System.Net;
using System.Text;
using Honeyslop.Common;
using Honeyslop.Data.Contracts;
using Honeyslop.Data.Entities;
using Honeyslop.Data.Enums;
using Honeyslop.Data.Providers;
using Honeyslop.Data.Repositories;
using Honeyslop.Data.Requests;
using Honeyslop.Trap.Caching.Internals;
using Honeyslop.Trap.Generation.Internals;
using Honeyslop.Trap.Handlers.Internals;
using Honeyslop.Trap.Hits.Internals;
using Honeyslop.Trap.Options;
using Honeyslop.Trap.Requests;
using Honeyslop.Trap.Requests.Internals;
using Honeyslop.Trap.Responses;
using Honeyslop.Trap.Settings;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Http.Features;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging.Abstractions;
using Moq;

namespace Honeyslop.Trap.Tests.Handlers;

[TestClass]
public sealed class TrapHandlerTests
{
    [TestMethod]
    public async Task HandleAsync_BinaryFile_RespondsNotFoundWithoutStorage()
    {
        using var sut = new Sut();
        var context = Request("GET", "/favicon.ico");

        await sut.Handler.HandleAsync(context);

        Assert.AreEqual(StatusCodes.Status404NotFound, context.Response.StatusCode);
        Assert.AreEqual("nginx", context.Response.Headers.Server.ToString());
        StringAssert.Contains(Body(context), "<center>nginx</center>");
        sut.Repository.Verify(x => x.GetByKeyHashOrDefaultAsync(It.IsAny<byte[]>(), It.IsAny<CancellationToken>()), Times.Never);
        var record = sut.LoggedRecord();
        Assert.AreEqual(RequestOutcome.Static, record.Outcome);
        Assert.AreEqual("/favicon.ico", record.Target);
        Assert.AreEqual("203.0.113.7", record.ClientIp);
        Assert.AreEqual(404, record.ResponseStatus);
        Assert.IsNull(record.EntryId);
    }

    [TestMethod]
    public async Task HandleAsync_CookiesAndLongHeaders_AreSearchedInFullThoughLoggedInPart()
    {
        using var sut = new Sut();
        var context = Request("GET", "/favicon.ico");
        context.Request.Headers.Cookie = "session=s3cret-cookie";
        context.Request.Headers["X-Long"] = new string('x', 5000) + "s3cret-tail";

        await sut.Handler.HandleAsync(context);

        Assert.IsTrue(sut.Log.TryRead(out var item));
        Assert.AreEqual(HoneytokenFields.Cookies, item.Text.Find("s3cret-cookie"));
        Assert.AreEqual(HoneytokenFields.Headers, item.Text.Find("s3cret-tail"));
        Assert.DoesNotContain("s3cret", item.Record.Headers!);
        Assert.AreEqual("session=s3cret-cookie", item.Record.Cookies);
    }

    [TestMethod]
    [DataRow(403, "403 Forbidden")]
    [DataRow(502, "502 Bad Gateway")]
    [DataRow(200, "")]
    public async Task HandleAsync_StaticFileWithAStatus_GetsItWithAPageOnlyForErrors(int status, string title)
    {
        using var sut = new Sut();
        sut.CurrentSettings = sut.CurrentSettings with
        {
            StaticStatus = status
        };
        var context = Request("GET", "/favicon.ico");

        await sut.Handler.HandleAsync(context);

        Assert.AreEqual(status, context.Response.StatusCode);
        Assert.AreEqual(title.Length > 0, Body(context).Contains($"<h1>{title}</h1>"));
        Assert.AreEqual(title.Length == 0, Body(context).Length == 0);
        var record = sut.LoggedRecord();
        Assert.AreEqual((RequestOutcome.Static, status), (record.Outcome, record.ResponseStatus));
    }

    [TestMethod]
    public async Task HandleAsync_StaticFileWithAnEntry_GetsWhateverAnswersTheRequestOfThatEntryNow()
    {
        using var sut = new Sut();
        sut.CurrentSettings = sut.CurrentSettings with
        {
            StaticAnswer = StaticAnswer.Entry,
            StaticEntryId = 3
        };
        var chosen = ReadyEntry(3);
        (chosen.Method, chosen.Host, chosen.Target, chosen.Status) = ("GET", "static.example.test", "/file", EntryStatus.Expired);
        var hash = RequestKey.Create("GET", "static.example.test", "/file").Hash;
        chosen.KeyHash = hash;
        sut.Repository.Setup(x => x.GetByIdOrDefaultAsync(3, It.IsAny<CancellationToken>())).ReturnsAsync(chosen);
        sut.Repository
            .Setup(x => x.GetByKeyHashOrDefaultAsync(It.Is<byte[]>(y => y.SequenceEqual(hash)), It.IsAny<CancellationToken>()))
            .ReturnsAsync(ReadyEntry(7));

        var first = Request("GET", "/favicon.ico");
        await sut.Handler.HandleAsync(first);
        var second = Request("POST", "/logo.png");
        await sut.Handler.HandleAsync(second);

        Assert.AreEqual("APP_KEY=base64:fake", Body(first));
        Assert.AreEqual("APP_KEY=base64:fake", Body(second));
        var record = sut.LoggedRecord();
        Assert.AreEqual((RequestOutcome.Hit, 7L, "/favicon.ico"), (record.Outcome, record.EntryId, record.Target));
        sut.Repository.Verify(x => x.GetByIdOrDefaultAsync(3, It.IsAny<CancellationToken>()), Times.Once);
        sut.Repository.Verify(x => x.GetByKeyHashOrDefaultAsync(It.IsAny<byte[]>(), It.IsAny<CancellationToken>()), Times.Once);
    }

    [TestMethod]
    public async Task HandleAsync_EntryForStatic_AnswersStaticFilesUntilItExpiresAndIsNeverGenerated()
    {
        using var sut = new Sut();
        sut.CurrentSettings = sut.CurrentSettings with
        {
            StaticAnswer = StaticAnswer.Entry,
            StaticEntryId = 3,
            StaticStatus = 410
        };
        var written = ReadyEntry(3);
        (written.ForStatic, written.KeyHash) = (true, EntryKey.ForStatic().Hash);
        sut.Repository.Setup(x => x.GetByIdOrDefaultAsync(3, It.IsAny<CancellationToken>())).ReturnsAsync(written);
        sut.Repository
            .SetupSequence(x => x.GetByKeyHashOrDefaultAsync(written.KeyHash, It.IsAny<CancellationToken>()))
            .ReturnsAsync((Entry?)null)
            .ReturnsAsync(written);

        var gone = Request("GET", "/favicon.ico");
        await sut.Handler.HandleAsync(gone);
        var served = Request("GET", "/logo.png");
        await sut.Handler.HandleAsync(served);

        Assert.AreEqual(410, gone.Response.StatusCode);
        Assert.AreEqual(RequestOutcome.Static, sut.LoggedRecord().Outcome);
        Assert.AreEqual("APP_KEY=base64:fake", Body(served));
        sut.Repository.Verify(x => x.TryAddAsync(It.IsAny<Entry>(), It.IsAny<CancellationToken>()), Times.Never);
    }

    [TestMethod]
    public async Task HandleAsync_StaticFileWithAnEntryThatIsGone_GetsTheStatus()
    {
        using var sut = new Sut();
        sut.CurrentSettings = sut.CurrentSettings with
        {
            StaticAnswer = StaticAnswer.Entry,
            StaticEntryId = 3,
            StaticStatus = 410
        };
        sut.Repository.Setup(x => x.GetByIdOrDefaultAsync(3, It.IsAny<CancellationToken>())).ReturnsAsync((Entry?)null);
        var context = Request("GET", "/favicon.ico");

        await sut.Handler.HandleAsync(context);

        Assert.AreEqual(410, context.Response.StatusCode);
        Assert.AreEqual(RequestOutcome.Static, sut.LoggedRecord().Outcome);
    }

    [TestMethod]
    [DataRow(true, RequestOutcome.Noise)]
    [DataRow(false, RequestOutcome.Static)]
    public async Task HandleAsync_StaticFileWithNoise_GetsItOnlyWhileNoiseIsOn(bool enabled, RequestOutcome outcome)
    {
        using var noise = new NoiseFiles();
        using var sut = NoisySut(noise, null);
        sut.CurrentSettings = sut.CurrentSettings with
        {
            NoiseEnabled = enabled,
            StaticAnswer = StaticAnswer.Noise,
            StaticNoise = NoiseTier.Tier3
        };
        var context = Request("GET", "/favicon.ico");

        await sut.Handler.HandleAsync(context);

        Assert.AreEqual(outcome, sut.LoggedRecord().Outcome);
        Assert.AreEqual(enabled ? 200 : 404, context.Response.StatusCode);
        if (enabled)
            CollectionAssert.AreEqual(noise.Content(NoiseTier.Tier3), ((MemoryStream)context.Response.Body).ToArray());
    }

    [TestMethod]
    public async Task HandleAsync_NoisyClient_GetsTheFileOfItsTierInsteadOfAnAnswer()
    {
        using var noise = new NoiseFiles();
        using var sut = NoisySut(noise, NoiseTier.Tier2);
        var context = Request("GET", "/.env");

        await sut.Handler.HandleAsync(context);

        Assert.AreEqual(StatusCodes.Status200OK, context.Response.StatusCode);
        Assert.AreEqual("gzip", context.Response.Headers.ContentEncoding.ToString());
        Assert.AreEqual(noise.Content(NoiseTier.Tier2).Length, context.Response.ContentLength);
        CollectionAssert.AreEqual(noise.Content(NoiseTier.Tier2), ((MemoryStream)context.Response.Body).ToArray());
        Assert.IsTrue(sut.Log.TryRead(out var started));
        Assert.IsFalse(started!.IsUpdate);
        Assert.AreEqual(RequestOutcome.Noise, started.Record.Outcome);
        Assert.IsTrue(sut.Log.TryRead(out var finished));
        Assert.IsTrue(finished!.IsUpdate);
        Assert.AreSame(started.Record, finished.Record);
        Assert.AreEqual((RequestOutcome.Noise, 200), (finished.Record.Outcome, finished.Record.ResponseStatus));
        Assert.IsNull(finished.Record.EntryId);
    }

    [TestMethod]
    public async Task HandleAsync_NoisyClientWithAutoDelay_TricklesTheFileEvenlyUntilTheLearnedDelay()
    {
        var time = new DelayRecorder();
        using var noise = new NoiseFiles();
        using var sut = NoisySut(noise, NoiseTier.Tier1, time, TimeSpan.FromSeconds(4));
        sut.CurrentSettings = sut.CurrentSettings with
        {
            AutoDelayEnabled = true
        };
        var context = Request("GET", "/favicon.ico");
        var body = new WriteRecorder();
        context.Response.Body = body;

        await sut.Handler.HandleAsync(context);

        CollectionAssert.AreEqual(noise.Content(NoiseTier.Tier1), body.ToArray());
        CollectionAssert.AreEqual(Enumerable.Repeat(TimeSpan.FromSeconds(1), 4).ToArray(), time.Delays);
        CollectionAssert.AreEqual(new long[]
        {
            0, 25_000, 50_000, 75_000, 100_000
        }, body.LengthsAtFlush.Distinct().ToArray());
    }

    [TestMethod]
    public async Task HandleAsync_NoisyClientHeadWithAutoDelay_WaitsAndGetsOnlyTheLength()
    {
        var time = new DelayRecorder();
        using var noise = new NoiseFiles();
        using var sut = NoisySut(noise, NoiseTier.Tier1, time, TimeSpan.FromSeconds(4));
        sut.CurrentSettings = sut.CurrentSettings with
        {
            AutoDelayEnabled = true
        };
        var context = Request("HEAD", "/");

        await sut.Handler.HandleAsync(context);

        Assert.AreEqual(noise.Content(NoiseTier.Tier1).Length, context.Response.ContentLength);
        Assert.AreEqual(0, context.Response.Body.Length);
        CollectionAssert.AreEqual(new[]
        {
            TimeSpan.FromSeconds(4)
        }, time.Delays);
    }

    [TestMethod]
    public async Task HandleAsync_EntryWithNoiseAndAutoDelayOff_WaitsTheDelayOfTheEntryAndSendsTheFileInOnePiece()
    {
        var time = new DelayRecorder();
        using var noise = new NoiseFiles();
        using var sut = NoisySut(noise, null, time, TimeSpan.FromSeconds(20));
        var entry = ReadyEntry(7);
        entry.Noise = NoiseTier.Tier2;
        entry.ResponseDelayMilliseconds = 1_500;
        sut.Repository
            .Setup(x => x.GetByKeyHashOrDefaultAsync(It.IsAny<byte[]>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(entry);
        var context = Request("GET", "/.env");

        await sut.Handler.HandleAsync(context);

        CollectionAssert.AreEqual(noise.Content(NoiseTier.Tier2), ((MemoryStream)context.Response.Body).ToArray());
        CollectionAssert.AreEqual(new[]
        {
            TimeSpan.FromMilliseconds(1_500)
        }, time.Delays);
    }

    [TestMethod]
    public async Task HandleAsync_NoisyClientThatHangsUp_StaysNoise()
    {
        using var noise = new NoiseFiles();
        using var sut = NoisySut(noise, NoiseTier.Tier1);
        var context = Request("GET", "/.env");
        context.RequestAborted = new CancellationToken(true);

        await sut.Handler.HandleAsync(context);

        sut.LoggedRecord();
        var record = sut.LoggedRecord();
        Assert.AreEqual((RequestOutcome.Noise, 499), (record.Outcome, record.ResponseStatus));
    }

    [TestMethod]
    public async Task HandleAsync_NoisyClientHead_GetsOnlyTheLength()
    {
        using var noise = new NoiseFiles();
        using var sut = NoisySut(noise, NoiseTier.Tier3);
        var context = Request("HEAD", "/");

        await sut.Handler.HandleAsync(context);

        Assert.AreEqual(noise.Content(NoiseTier.Tier3).Length, context.Response.ContentLength);
        Assert.AreEqual(0, context.Response.Body.Length);
    }

    [TestMethod]
    public async Task HandleAsync_NoiseOffInTheSettings_AnswersAsUsual()
    {
        using var noise = new NoiseFiles();
        using var sut = NoisySut(noise, NoiseTier.Tier1);
        sut.CurrentSettings = sut.CurrentSettings with
        {
            NoiseEnabled = false
        };
        var context = Request("GET", "/favicon.ico");

        await sut.Handler.HandleAsync(context);

        Assert.AreEqual(StatusCodes.Status404NotFound, context.Response.StatusCode);
        Assert.AreEqual(RequestOutcome.Static, sut.LoggedRecord().Outcome);
    }

    [TestMethod]
    public async Task HandleAsync_NoiseFileMissing_AnswersAsUsual()
    {
        using var noise = new NoiseFiles();
        using var sut = NoisySut(noise, NoiseTier.Tier1);
        File.Delete(Path.Combine(noise.Directory, "noise1"));
        var context = Request("GET", "/favicon.ico");

        await sut.Handler.HandleAsync(context);

        Assert.AreEqual(StatusCodes.Status404NotFound, context.Response.StatusCode);
        Assert.AreEqual(RequestOutcome.Static, sut.LoggedRecord().Outcome);
    }

    [TestMethod]
    public async Task HandleAsync_EntryWithNoise_GetsTheFileOfItsTierFromTheStoreAndThenFromTheCache()
    {
        using var noise = new NoiseFiles();
        using var sut = NoisySut(noise, null);
        var entry = ReadyEntry(7);
        entry.Noise = NoiseTier.Tier1;
        sut.Repository
            .Setup(x => x.GetByKeyHashOrDefaultAsync(It.IsAny<byte[]>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(entry);

        var stored = Request("GET", "/.env");
        var cached = Request("GET", "/.env");
        await sut.Handler.HandleAsync(stored);
        await sut.Handler.HandleAsync(cached);

        CollectionAssert.AreEqual(noise.Content(NoiseTier.Tier1), ((MemoryStream)stored.Response.Body).ToArray());
        CollectionAssert.AreEqual(noise.Content(NoiseTier.Tier1), ((MemoryStream)cached.Response.Body).ToArray());
        sut.Repository.Verify(x => x.GetByKeyHashOrDefaultAsync(It.IsAny<byte[]>(), It.IsAny<CancellationToken>()), Times.Once);
        sut.LoggedRecord();
        var record = sut.LoggedRecord();
        Assert.AreEqual((RequestOutcome.Noise, 7L), (record.Outcome, record.EntryId));
    }

    [TestMethod]
    public async Task HandleAsync_PendingEntryWithNoise_GetsNoiseWithoutWaitingForTheGeneration()
    {
        using var noise = new NoiseFiles();
        using var sut = NoisySut(noise, null);
        var entry = PendingEntry(5);
        entry.Noise = NoiseTier.Tier2;
        sut.Repository
            .Setup(x => x.GetByKeyHashOrDefaultAsync(It.IsAny<byte[]>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(entry);
        var context = Request("GET", "/admin");

        await sut.Handler.HandleAsync(context);

        CollectionAssert.AreEqual(noise.Content(NoiseTier.Tier2), ((MemoryStream)context.Response.Body).ToArray());
        sut.Repository.Verify(x => x.TouchRequestedAsync(It.IsAny<long>(), It.IsAny<DateTimeOffset>(), It.IsAny<CancellationToken>()), Times.Never);
    }

    [TestMethod]
    public async Task HandleAsync_ClientNoise_WinsOverTheNoiseOfTheEntry()
    {
        using var noise = new NoiseFiles();
        using var sut = NoisySut(noise, NoiseTier.Tier3);
        var entry = ReadyEntry(7);
        entry.Noise = NoiseTier.Tier1;
        sut.Repository
            .Setup(x => x.GetByKeyHashOrDefaultAsync(It.IsAny<byte[]>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(entry);
        var context = Request("GET", "/.env");

        await sut.Handler.HandleAsync(context);

        CollectionAssert.AreEqual(noise.Content(NoiseTier.Tier3), ((MemoryStream)context.Response.Body).ToArray());
        sut.Repository.Verify(x => x.GetByKeyHashOrDefaultAsync(It.IsAny<byte[]>(), It.IsAny<CancellationToken>()), Times.Never);
    }

    [TestMethod]
    public async Task HandleAsync_EntryNoiseWhileNoiseIsOff_ServesTheResponse()
    {
        using var noise = new NoiseFiles();
        using var sut = NoisySut(noise, null);
        sut.CurrentSettings = sut.CurrentSettings with
        {
            NoiseEnabled = false
        };
        var entry = ReadyEntry(7);
        entry.Noise = NoiseTier.Tier1;
        sut.Repository
            .Setup(x => x.GetByKeyHashOrDefaultAsync(It.IsAny<byte[]>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(entry);
        var context = Request("GET", "/.env");

        await sut.Handler.HandleAsync(context);

        Assert.AreEqual("APP_KEY=base64:fake", Body(context));
        Assert.AreEqual(RequestOutcome.Hit, sut.LoggedRecord().Outcome);
    }

    [TestMethod]
    public async Task HandleAsync_AnyRequest_IsLoggedWithHeadersButWithoutCookieValues()
    {
        using var sut = new Sut();
        var context = Request("POST", "/x.zip", "user=admin&pass=123456");
        context.Request.Headers.Cookie = "auth_session=secret-value; theme=dark";
        context.Request.Headers.Authorization = "Basic YWRtaW46YWRtaW4=";

        await sut.Handler.HandleAsync(context);

        var record = sut.LoggedRecord();
        Assert.AreEqual("POST", record.Method);
        Assert.AreEqual("kms.example.test", record.Host);
        Assert.AreEqual("user=admin&pass=123456", record.Body);
        StringAssert.Contains(record.Headers, "Cookie: auth_session=…; theme=…\n");
        StringAssert.Contains(record.Headers, "Authorization: Basic YWRtaW46YWRtaW4=\n");
        Assert.DoesNotContain("secret-value", record.Headers!);
    }

    [TestMethod]
    public async Task HandleAsync_WaitingRequest_IsLoggedFirstAndUpdatedWhenAnswered()
    {
        using var sut = new Sut();
        sut.Repository
            .Setup(x => x.GetByKeyHashOrDefaultAsync(It.IsAny<byte[]>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(PendingEntry(5));

        var context = Request("GET", "/admin");
        var handling = sut.Handler.HandleAsync(context);
        Assert.IsTrue(sut.Log.TryRead(out var waiting));
        Assert.IsNotNull(waiting);
        Assert.IsFalse(waiting.IsUpdate);
        Assert.AreEqual(RequestOutcome.Waiting, waiting.Record.Outcome);
        Assert.AreEqual(5, waiting.Record.EntryId);

        sut.Watcher.Complete(5, Generated(5, 200, "admin panel"));
        await handling;
        Assert.IsTrue(sut.Log.TryRead(out var answered));
        Assert.IsNotNull(answered);
        Assert.IsTrue(answered.IsUpdate);
        Assert.AreSame(waiting.Record, answered.Record);
        Assert.AreEqual(RequestOutcome.Generated, answered.Record.Outcome);
        Assert.AreEqual(200, answered.Record.ResponseStatus);
    }

    [TestMethod]
    public async Task HandleAsync_ReadyEntry_ServesStoredResponseAndCachesIt()
    {
        using var sut = new Sut();
        sut.Repository
            .Setup(x => x.GetByKeyHashOrDefaultAsync(
                It.Is<byte[]>(hash => hash.SequenceEqual(RequestKey.Create("GET", "kms.example.test", "/.env").Hash)),
                It.IsAny<CancellationToken>()))
            .ReturnsAsync(ReadyEntry(7));

        var first = Request("GET", "/.env");
        var second = Request("HEAD", "/.env");
        await sut.Handler.HandleAsync(first);
        await sut.Handler.HandleAsync(second);

        Assert.AreEqual(StatusCodes.Status200OK, first.Response.StatusCode);
        Assert.AreEqual("APP_KEY=base64:fake", Body(first));
        Assert.AreEqual("text/plain; charset=utf-8", first.Response.ContentType);
        Assert.AreEqual("sandbox; default-src 'none'; img-src 'self' data:; style-src 'self' 'unsafe-inline'; font-src 'self' data:",
            first.Response.Headers.ContentSecurityPolicy.ToString());
        Assert.AreEqual(string.Empty, Body(second));
        Assert.AreEqual(19, second.Response.ContentLength);
        CollectionAssert.AreEqual(new[]
        {
            7L
        }, sut.Hits.Drain().Where(x => x.Count == 2).Select(x => x.EntryId).ToArray());
        sut.Repository.Verify(x => x.GetByKeyHashOrDefaultAsync(It.IsAny<byte[]>(), It.IsAny<CancellationToken>()), Times.Once);
    }

    [TestMethod]
    public async Task HandleAsync_EntryWithItsOwnDelay_WaitsThatLongBeforeAnswering()
    {
        var time = new DelayRecorder();
        using var sut = new Sut(time, x => x.ResponseDelay = TimeSpan.FromSeconds(1));
        sut.CurrentSettings = sut.CurrentSettings with
        {
            ResponseDelayMilliseconds = 10_000
        };
        var entry = ReadyEntry(7);
        entry.ResponseDelayMilliseconds = 3_250;
        sut.Repository
            .Setup(x => x.GetByKeyHashOrDefaultAsync(It.IsAny<byte[]>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(entry);

        var context = Request("GET", "/.env");
        await sut.Handler.HandleAsync(context);

        Assert.AreEqual("APP_KEY=base64:fake", Body(context));
        CollectionAssert.AreEqual(new[]
        {
            TimeSpan.FromMilliseconds(3_250)
        }, time.Delays);
    }

    [TestMethod]
    [DataRow(1_000, 2_250)]
    [DataRow(3_250, 0)]
    [DataRow(5_700, 0)]
    public async Task HandleAsync_TimeAlreadySpentOnTheRequest_CountsTowardsTheDelay(int spentMs, int waitedMs)
    {
        var time = new DelayRecorder();
        using var sut = new Sut(time);
        var entry = ReadyEntry(7);
        entry.ResponseDelayMilliseconds = 3_250;
        sut.Repository
            .Setup(x => x.GetByKeyHashOrDefaultAsync(It.IsAny<byte[]>(), It.IsAny<CancellationToken>()))
            .Callback(() => time.Advance(TimeSpan.FromMilliseconds(spentMs)))
            .ReturnsAsync(entry);

        await sut.Handler.HandleAsync(Request("GET", "/.env"));

        CollectionAssert.AreEqual(waitedMs == 0
            ? Array.Empty<TimeSpan>()
            : new[]
            {
                TimeSpan.FromMilliseconds(waitedMs)
            }, time.Delays);
    }

    [TestMethod]
    public async Task HandleAsync_AutoDelay_TricklesTheBodySoTheLastByteLeavesAtTheLearnedDelay()
    {
        var time = new DelayRecorder();
        using var sut = new Sut(time);
        sut.CurrentSettings = sut.CurrentSettings with
        {
            AutoDelayEnabled = true
        };
        sut.ClientSettings
            .Setup(x => x.GetAsync("203.0.113.7", It.IsAny<CancellationToken>()))
            .ReturnsAsync(new PersonalSettings(null, TimeSpan.FromMilliseconds(3_250), null));
        var entry = ReadyEntry(7);
        entry.ResponseDelayMilliseconds = 60_000;
        sut.Repository
            .Setup(x => x.GetByKeyHashOrDefaultAsync(It.IsAny<byte[]>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(entry);

        var context = Request("GET", "/.env");
        await sut.Handler.HandleAsync(context);

        Assert.AreEqual("APP_KEY=base64:fake", Body(context));
        Assert.AreEqual(19, context.Response.ContentLength);
        Assert.HasCount(4, time.Delays);
        Assert.AreEqual(3_250, time.Delays.Sum(x => x.TotalMilliseconds), 2);
        Assert.IsTrue(time.Delays.All(x => x <= TimeSpan.FromSeconds(1)));
    }

    [TestMethod]
    public async Task HandleAsync_AutoDelay_NewClientWaitsTheMiddleOfTheRange_OneChunkASecondAtMost()
    {
        var time = new DelayRecorder();
        using var sut = new Sut(time);
        sut.CurrentSettings = sut.CurrentSettings with
        {
            AutoDelayEnabled = true,
            AutoDelayMinMilliseconds = 0,
            AutoDelayMaxMilliseconds = 30_000
        };
        sut.Repository
            .Setup(x => x.GetByKeyHashOrDefaultAsync(It.IsAny<byte[]>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(ReadyEntry(7));

        var context = Request("GET", "/.env");
        await sut.Handler.HandleAsync(context);

        Assert.AreEqual("APP_KEY=base64:fake", Body(context));
        CollectionAssert.AreEqual(Enumerable.Repeat(TimeSpan.FromSeconds(1), 15).ToArray(), time.Delays);
    }

    [TestMethod]
    public async Task HandleAsync_AutoDelay_TooShortABody_WaitsFirstAndThenSendsAByteASecond()
    {
        var time = new DelayRecorder();
        using var sut = new Sut(time);
        sut.CurrentSettings = sut.CurrentSettings with
        {
            AutoDelayEnabled = true
        };
        sut.ClientSettings
            .Setup(x => x.GetAsync("203.0.113.7", It.IsAny<CancellationToken>()))
            .ReturnsAsync(new PersonalSettings(TimeSpan.FromSeconds(10), TimeSpan.FromSeconds(20), null));
        var entry = ReadyEntry(7);
        entry.ResponseBody = "ok!";
        sut.Repository
            .Setup(x => x.GetByKeyHashOrDefaultAsync(It.IsAny<byte[]>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(entry);

        var context = Request("GET", "/.env");
        await sut.Handler.HandleAsync(context);

        Assert.AreEqual("ok!", Body(context));
        CollectionAssert.AreEqual(new[]
        {
            TimeSpan.FromSeconds(7), TimeSpan.FromSeconds(1), TimeSpan.FromSeconds(1), TimeSpan.FromSeconds(1)
        }, time.Delays);
    }

    [TestMethod]
    public async Task HandleAsync_AutoDelayOff_IgnoresLearnedDelaysAndAnswersInOnePiece()
    {
        var time = new DelayRecorder();
        using var sut = new Sut(time);
        sut.ClientSettings
            .Setup(x => x.GetAsync("203.0.113.7", It.IsAny<CancellationToken>()))
            .ReturnsAsync(new PersonalSettings(null, TimeSpan.FromSeconds(20), null));
        var entry = ReadyEntry(7);
        entry.ResponseDelayMilliseconds = 1_500;
        sut.Repository
            .Setup(x => x.GetByKeyHashOrDefaultAsync(It.IsAny<byte[]>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(entry);

        var context = Request("GET", "/.env");
        await sut.Handler.HandleAsync(context);

        Assert.AreEqual("APP_KEY=base64:fake", Body(context));
        CollectionAssert.AreEqual(new[]
        {
            TimeSpan.FromMilliseconds(1_500)
        }, time.Delays);
    }

    [TestMethod]
    public async Task HandleAsync_ClientWithADelay_WaitsThatLongEvenIfTheEntryHasItsOwn()
    {
        var time = new DelayRecorder();
        using var sut = new Sut(time, x => x.ResponseDelay = TimeSpan.FromSeconds(1));
        sut.CurrentSettings = sut.CurrentSettings with
        {
            ResponseDelayMilliseconds = 10_000
        };
        sut.ClientSettings
            .Setup(x => x.GetAsync("203.0.113.7", It.IsAny<CancellationToken>()))
            .ReturnsAsync(new PersonalSettings(TimeSpan.FromMilliseconds(750), null, null));
        var entry = ReadyEntry(7);
        entry.ResponseDelayMilliseconds = 3_250;
        sut.Repository
            .Setup(x => x.GetByKeyHashOrDefaultAsync(It.IsAny<byte[]>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(entry);

        var context = Request("GET", "/.env");
        context.Connection.RemoteIpAddress = IPAddress.Parse("::ffff:203.0.113.7");
        await sut.Handler.HandleAsync(context);

        CollectionAssert.AreEqual(new[]
        {
            TimeSpan.FromMilliseconds(750)
        }, time.Delays);
        Assert.AreEqual("203.0.113.7", sut.LoggedRecord().ClientIp);
    }

    [TestMethod]
    [DataRow(4, 2, 4)]
    [DataRow(-1, 2, 2)]
    [DataRow(-1, 0, 0)]
    public async Task HandleAsync_EntryWithoutADelay_TakesTheSettingThenTheEnvironment(int setting, int environment, int expected)
    {
        var time = new DelayRecorder();
        using var sut = new Sut(time, x => x.ResponseDelay = TimeSpan.FromSeconds(environment));
        sut.CurrentSettings = sut.CurrentSettings with
        {
            ResponseDelayMilliseconds = setting < 0 ? null : setting * 1000
        };
        sut.Repository
            .Setup(x => x.GetByKeyHashOrDefaultAsync(It.IsAny<byte[]>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(ReadyEntry(7));

        await sut.Handler.HandleAsync(Request("GET", "/.env"));

        CollectionAssert.AreEqual(expected == 0
            ? Array.Empty<TimeSpan>()
            : new[]
            {
                TimeSpan.FromSeconds(expected)
            }, time.Delays);
    }

    [TestMethod]
    public async Task HandleAsync_StaticFile_IsNotDelayed()
    {
        var time = new DelayRecorder();
        using var sut = new Sut(time, x => x.ResponseDelay = TimeSpan.FromSeconds(5));

        await sut.Handler.HandleAsync(Request("GET", "/favicon.ico"));

        Assert.IsEmpty(time.Delays);
    }

    [TestMethod]
    public async Task HandleAsync_NewPath_QueuesTheEntryAndServesItsGeneration()
    {
        using var sut = new Sut();
        Entry? queued = null;
        sut.Repository
            .Setup(x => x.GetByKeyHashOrDefaultAsync(It.IsAny<byte[]>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync((Entry?)null);
        sut.Repository
            .Setup(x => x.TryAddAsync(It.IsAny<Entry>(), It.IsAny<CancellationToken>()))
            .Callback<Entry, CancellationToken>((entry, _) =>
            {
                entry.Id = 42;
                queued = entry;
            })
            .ReturnsAsync(true);

        var context = Request("POST", "/api/login?next=%2F", "{\"login\":\"admin\"}");
        context.Connection.RemoteIpAddress = IPAddress.Parse("::ffff:203.0.113.7");
        await sut.HandleAndCompleteAsync(context, 42, Generated(42, 201, "{\"ok\":false}"));

        Assert.AreEqual(201, context.Response.StatusCode);
        Assert.AreEqual("{\"ok\":false}", Body(context));
        Assert.IsNotNull(queued);
        Assert.AreEqual(EntryStatus.Pending, queued.Status);
        Assert.IsNull(queued.ClaimedBy);
        Assert.IsNull(queued.ClaimedAt);
        Assert.IsNotNull(queued.RequestedAt);
        Assert.AreEqual("POST", queued.Method);
        Assert.AreEqual("kms.example.test", queued.Host);
        Assert.AreEqual("/api/login?next=%2F", queued.Target);
        Assert.AreEqual("203.0.113.7", queued.ClientIp);
        Assert.AreEqual("zgrab/0.x", queued.UserAgent);
        Assert.AreEqual("{\"login\":\"admin\"}", queued.RequestBody);
        StringAssert.Contains(queued.RequestHeaders, "User-Agent: zgrab/0.x\n");
        CollectionAssert.AreEqual(RequestKey.Create("POST", "kms.example.test", "/api/login?next=%2F").Hash, queued.KeyHash);
        var record = sut.LoggedRecord();
        Assert.AreEqual(RequestOutcome.Generated, record.Outcome);
        Assert.AreEqual(42, record.EntryId);
    }

    [TestMethod]
    public async Task HandleAsync_LostInsertRace_WaitsForTheExistingEntry()
    {
        using var sut = new Sut();
        sut.Repository
            .SetupSequence(x => x.GetByKeyHashOrDefaultAsync(It.IsAny<byte[]>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync((Entry?)null)
            .ReturnsAsync(PendingEntry(77));
        sut.Repository
            .Setup(x => x.TryAddAsync(It.IsAny<Entry>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(false);

        var context = Request("GET", "/admin");
        await sut.HandleAndCompleteAsync(context, 77, Generated(77, 200, "panel"));

        Assert.AreEqual(200, context.Response.StatusCode);
        Assert.AreEqual("panel", Body(context));
    }

    [TestMethod]
    public async Task HandleAsync_EntryGeneratedElsewhere_WaitsForIt()
    {
        using var sut = new Sut();
        sut.Repository
            .Setup(x => x.GetByKeyHashOrDefaultAsync(It.IsAny<byte[]>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(PendingEntry(5, "other-instance"));

        var context = Request("GET", "/admin");
        await sut.HandleAndCompleteAsync(context, 5, Generated(5, 200, "admin panel"));

        Assert.AreEqual(200, context.Response.StatusCode);
        Assert.AreEqual("admin panel", Body(context));
        sut.Repository.Verify(x => x.TryAddAsync(It.IsAny<Entry>(), It.IsAny<CancellationToken>()), Times.Never);
        sut.Repository.Verify(x => x.TouchRequestedAsync(5, It.IsAny<DateTimeOffset>(), It.IsAny<CancellationToken>()), Times.Once);
    }

    [TestMethod]
    public async Task HandleAsync_FailedEntryWithAttemptsLeft_WaitsForTheRetry()
    {
        using var sut = new Sut();
        sut.Repository
            .Setup(x => x.GetByKeyHashOrDefaultAsync(It.IsAny<byte[]>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(new Entry
            {
                Id = 9,
                Status = EntryStatus.Failed,
                Attempts = 1
            });

        var context = Request("GET", "/panel");
        await sut.HandleAndCompleteAsync(context, 9, Generated(9, 200, "<html>panel</html>"));

        Assert.AreEqual(200, context.Response.StatusCode);
        Assert.AreEqual("<html>panel</html>", Body(context));
    }

    [TestMethod]
    public async Task HandleAsync_FailedEntryOutOfAttempts_RespondsFallbackAtOnce()
    {
        using var sut = new Sut();
        sut.Repository
            .Setup(x => x.GetByKeyHashOrDefaultAsync(It.IsAny<byte[]>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(new Entry
            {
                Id = 9,
                Status = EntryStatus.Failed,
                Attempts = 1,
                Exhausted = true
            });

        var context = Request("GET", "/panel");
        await sut.Handler.HandleAsync(context);

        Assert.AreEqual(StatusCodes.Status404NotFound, context.Response.StatusCode);
        var record = sut.LoggedRecord();
        Assert.AreEqual(RequestOutcome.Fallback, record.Outcome);
        Assert.IsLessThan(1000, record.DurationMs);
    }

    [TestMethod]
    public async Task HandleAsync_GenerationDisabled_RespondsFallbackWithoutQueueing()
    {
        using var sut = new Sut();
        sut.CurrentSettings = sut.CurrentSettings with
        {
            GenerationEnabled = false
        };
        sut.Repository
            .Setup(x => x.GetByKeyHashOrDefaultAsync(It.IsAny<byte[]>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync((Entry?)null);

        var context = Request("GET", "/wp-login.php");
        await sut.Handler.HandleAsync(context);

        Assert.AreEqual(StatusCodes.Status404NotFound, context.Response.StatusCode);
        sut.Repository.Verify(x => x.GetByKeyHashOrDefaultAsync(It.IsAny<byte[]>(), It.IsAny<CancellationToken>()), Times.Once);
        sut.Repository.Verify(x => x.TryAddAsync(It.IsAny<Entry>(), It.IsAny<CancellationToken>()), Times.Never);
    }

    [TestMethod]
    public async Task HandleAsync_NotReadyInTime_RespondsFallback()
    {
        using var sut = new Sut(new DelayRecorder());
        sut.Repository
            .Setup(x => x.GetByKeyHashOrDefaultAsync(It.IsAny<byte[]>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(PendingEntry(5));

        var context = Request("GET", "/admin");
        await sut.Handler.HandleAsync(context);

        Assert.AreEqual(StatusCodes.Status404NotFound, context.Response.StatusCode);
        var record = sut.LoggedRecord();
        Assert.AreEqual(RequestOutcome.Fallback, record.Outcome);
    }

    [TestMethod]
    public async Task HandleAsync_ClientLeavesWhileWaiting_IsLoggedAsAbandoned()
    {
        using var sut = new Sut();
        sut.Repository
            .Setup(x => x.GetByKeyHashOrDefaultAsync(It.IsAny<byte[]>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(PendingEntry(5));
        using var aborted = new CancellationTokenSource();
        var context = Request("GET", "/admin/login");
        context.RequestAborted = aborted.Token;

        var handling = sut.Handler.HandleAsync(context);
        await aborted.CancelAsync();
        await handling;

        var record = sut.LoggedRecord();
        Assert.AreEqual(RequestOutcome.Abandoned, record.Outcome);
        Assert.AreEqual(499, record.ResponseStatus);
    }

    [TestMethod]
    [DataRow(0, 40, false)]
    [DataRow(30, 40, true)]
    [DataRow(30, 1, false)]
    public async Task HandleAsync_ReadyEntryAboutToExpireAsUnused_IsMarkedUsedAtOnce(int keepUnusedDays, int unusedDays, bool atOnce)
    {
        using var sut = new Sut();
        sut.CurrentSettings = sut.CurrentSettings with
        {
            KeepUnused = TimeSpan.FromDays(keepUnusedDays)
        };
        var entry = ReadyEntry(7);
        entry.CreatedAt = DateTimeOffset.UtcNow.AddDays(-50);
        entry.LastHitAt = DateTimeOffset.UtcNow.AddDays(-unusedDays);
        sut.Repository.Setup(x => x.GetByKeyHashOrDefaultAsync(It.IsAny<byte[]>(), It.IsAny<CancellationToken>())).ReturnsAsync(entry);
        sut.Repository.Setup(x => x.AddHitsAsync(7, 1, It.IsAny<DateTimeOffset>(), It.IsAny<CancellationToken>())).Returns(Task.CompletedTask);

        await sut.Handler.HandleAsync(Request("GET", "/.env"));

        sut.Repository.Verify(x => x.AddHitsAsync(7, 1, It.IsAny<DateTimeOffset>(), It.IsAny<CancellationToken>()), atOnce ? Times.Once : Times.Never);
        Assert.HasCount(atOnce ? 0 : 1, sut.Hits.Drain());
    }

    private static Entry ReadyEntry(long id)
    {
        return new Entry
        {
            Id = id,
            Method = "GET",
            Host = "kms.example.test",
            Target = "/.env",
            Status = EntryStatus.Ready,
            ResponseStatus = 200,
            ResponseHeaders =
            [
                new ResponseHeader
                {
                    Name = "Content-Type",
                    Value = "text/plain; charset=utf-8"
                }
            ],
            ResponseBody = "APP_KEY=base64:fake"
        };
    }

    private static Entry PendingEntry(long id, string? claimedBy = null)
    {
        return new Entry
        {
            Id = id,
            Status = EntryStatus.Pending,
            ClaimedBy = claimedBy,
            ClaimedAt = claimedBy is null ? null : DateTimeOffset.UtcNow
        };
    }

    private static CachedResponse Generated(long entryId, int status, string body)
    {
        return new CachedResponse(
            entryId,
            status,
            [
                new ResponseHeader
                {
                    Name = "Content-Type",
                    Value = "application/json"
                }
            ],
            Encoding.UTF8.GetBytes(body));
    }

    private static DefaultHttpContext Request(string method, string target, string? body = null)
    {
        var context = new DefaultHttpContext();
        context.Request.Method = method;
        context.Request.Host = new HostString("Kms.Example.Test");
        context.Features.Get<IHttpRequestFeature>()!.RawTarget = target;
        context.Request.Headers.UserAgent = "zgrab/0.x";
        context.Connection.RemoteIpAddress = IPAddress.Parse("203.0.113.7");
        if (body is not null)
        {
            context.Request.ContentType = "application/json";
            context.Request.Body = new MemoryStream(Encoding.UTF8.GetBytes(body));
        }

        context.Response.Body = new MemoryStream();
        return context;
    }

    private static Sut NoisySut(NoiseFiles noise, NoiseTier? tier, TimeProvider? time = null, TimeSpan? learned = null)
    {
        var sut = new Sut(time, x => x.NoiseDirectory = noise.Directory);
        sut.CurrentSettings = sut.CurrentSettings with
        {
            NoiseEnabled = true
        };
        sut.ClientSettings
            .Setup(x => x.GetAsync("203.0.113.7", It.IsAny<CancellationToken>()))
            .ReturnsAsync(new PersonalSettings(null, learned, tier));
        return sut;
    }

    private static string Body(HttpContext context)
    {
        return Encoding.UTF8.GetString(((MemoryStream)context.Response.Body).ToArray());
    }

    private sealed class NoiseFiles : IDisposable
    {
        public NoiseFiles()
        {
            System.IO.Directory.CreateDirectory(Directory);
            foreach (var tier in Enum.GetValues<NoiseTier>())
                File.WriteAllBytes(Path.Combine(Directory, $"noise{(int)tier}"), Content(tier));
        }

        public string Directory { get; } = Path.Combine(Path.GetTempPath(), "honeyslop-noise-" + Guid.NewGuid().ToString("N"));

        public void Dispose()
        {
            System.IO.Directory.Delete(Directory, true);
        }

        public byte[] Content(NoiseTier tier)
        {
            return [.. Enumerable.Range(0, 100_000 * (int)tier).Select(x => (byte)(x * (int)tier))];
        }
    }

    private sealed class WriteRecorder : MemoryStream
    {
        public List<long> LengthsAtFlush { get; } = [];

        public override Task FlushAsync(CancellationToken cancellationToken)
        {
            LengthsAtFlush.Add(Length);
            return base.FlushAsync(cancellationToken);
        }
    }

    private sealed class DelayRecorder : TimeProvider
    {
        private readonly List<TimeSpan> _delays = [];
        private long _timestamp;

        public override long TimestampFrequency => TimeSpan.TicksPerSecond;

        public TimeSpan[] Delays
        {
            get
            {
                lock (_delays)
                {
                    return [.. _delays];
                }
            }
        }

        public override long GetTimestamp()
        {
            return Interlocked.Read(ref _timestamp);
        }

        public void Advance(TimeSpan elapsed)
        {
            Interlocked.Add(ref _timestamp, elapsed.Ticks);
        }

        public override ITimer CreateTimer(TimerCallback callback, object? state, TimeSpan dueTime, TimeSpan period)
        {
            lock (_delays)
            {
                _delays.Add(dueTime);
            }

            Advance(dueTime);
            return base.CreateTimer(callback, state, TimeSpan.Zero, period);
        }
    }

    private sealed class Sut : IDisposable
    {
        public Sut(TimeProvider? time = null, Action<TrapOptions>? configure = null)
        {
            var options = TestOptions.Trap(configure);
            Settings
                .Setup(x => x.GetAsync(It.IsAny<CancellationToken>()))
                .ReturnsAsync(() => CurrentSettings);
            var globalCancellationTokenSource = new Mock<IGlobalCancellationTokenSource>();
            globalCancellationTokenSource
                .SetupGet(x => x.Token)
                .Returns(CancellationToken.None);
            Cache = new ResponseCache(options);
            Cache.Enable();
            Watcher = new EntryWatcher(
                new ServiceCollection().BuildServiceProvider().GetRequiredService<IServiceScopeFactory>(),
                options,
                time ?? TimeProvider.System,
                NullLogger<EntryWatcher>.Instance);
            var serverTime = new Mock<IServerTimeRepository>();
            serverTime.Setup(x => x.GetNowAsync(It.IsAny<CancellationToken>())).ReturnsAsync(() => DateTimeOffset.UtcNow);
            Handler = new TrapHandler(
                new RequestClassifier(options),
                new StaticEntry(new ServiceCollection().AddScoped(_ => Repository.Object).BuildServiceProvider().GetRequiredService<IServiceScopeFactory>()),
                Cache,
                Repository.Object,
                serverTime.Object,
                Watcher,
                Hits,
                Settings.Object,
                ClientSettings.Object,
                Log,
                globalCancellationTokenSource.Object,
                options,
                time ?? TimeProvider.System,
                NullLogger<TrapHandler>.Instance);
        }

        public Mock<IEntryRepository> Repository { get; } = CreateRepository();
        public Mock<ISettingsProvider> Settings { get; } = new();
        public Mock<IClientSettings> ClientSettings { get; } = new();

        public HoneyslopSettings CurrentSettings { get; set; } = HoneyslopSettings.Default with
        {
            GenerationWait = TimeSpan.FromSeconds(5)
        };

        public HitCounter Hits { get; } = new();
        public RequestLog Log { get; } = new();
        public ResponseCache Cache { get; }
        public EntryWatcher Watcher { get; }
        public TrapHandler Handler { get; }

        public void Dispose()
        {
            Cache.Dispose();
            Watcher.Dispose();
        }

        public RequestRecord LoggedRecord()
        {
            Assert.IsTrue(Log.TryRead(out var item));
            Assert.IsNotNull(item);
            return item.Record;
        }

        private static Mock<IEntryRepository> CreateRepository()
        {
            var repository = new Mock<IEntryRepository>(MockBehavior.Strict);
            repository
                .Setup(x => x.TouchRequestedAsync(It.IsAny<long>(), It.IsAny<DateTimeOffset>(), It.IsAny<CancellationToken>()))
                .Returns(Task.CompletedTask);
            return repository;
        }

        public async Task HandleAndCompleteAsync(HttpContext context, long entryId, CachedResponse response)
        {
            var handling = Handler.HandleAsync(context);
            Watcher.Complete(entryId, response);
            await handling;
        }
    }
}