using Honeyslop.Admin.Core.Clients;
using Honeyslop.Admin.Core.Contracts;
using Honeyslop.Admin.Core.Exceptions;
using Honeyslop.Admin.Core.Options;
using Honeyslop.Admin.Core.Services;
using Honeyslop.Admin.Core.Services.Internals;
using Honeyslop.Common;
using Honeyslop.Data.Contracts;
using Honeyslop.Data.Entities;
using Honeyslop.Data.Enums;
using Honeyslop.Data.Repositories;
using Honeyslop.Data.Requests;
using Moq;

namespace Honeyslop.Admin.Core.Tests.Services;

[TestClass]
public sealed class EntriesServiceTests
{
    private static readonly DateTimeOffset Now = new(2026, 11, 19, 9, 0, 0, TimeSpan.Zero);

    private readonly Mock<IEntryRepository> _entries = new();
    private readonly Mock<ISettingsRepository> _settings = new();
    private Entry[] _replacements = [];

    [TestInitialize]
    public void Initialize()
    {
        _settings
            .Setup(x => x.GetAsync(It.IsAny<string?>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(new Settings());
        _entries
            .Setup(x =>
                x.TryReplaceAsync(
                    It.IsAny<IReadOnlyCollection<Entry>>(),
                    It.IsAny<DateTimeOffset>(),
                    It.IsAny<CancellationToken>()
                )
            )
            .Callback<IReadOnlyCollection<Entry>, DateTimeOffset, CancellationToken>(
                (replacements, _, _) =>
                {
                    _replacements = [.. replacements];
                    var id = 100;
                    foreach (var replacement in _replacements)
                        replacement.Id = ++id;
                }
            )
            .ReturnsAsync(true);
    }

    [TestMethod]
    public async Task RegenerateAsync_QueuesACopyOfEveryActiveEntryWithTheGuidance()
    {
        Active(Ready(1, "/SDK/webLanguage"), Ready(2, "/.aws/credentials"));

        var change = await Service(Viewers.Operator)
            .RegenerateAsync([1, 2, 3], "  Answer as a Hikvision camera  ", default, CancellationToken.None);

        Assert.IsTrue(change.Changed);
        CollectionAssert.AreEqual(new long[] { 101, 102 }, change.Ids);
        Assert.HasCount(2, _replacements);
        foreach (var replacement in _replacements)
        {
            Assert.AreEqual(EntryStatus.Pending, replacement.Status);
            Assert.AreEqual("Answer as a Hikvision camera", replacement.Guidance);
            Assert.AreEqual("operator", replacement.ChangedBy);
            Assert.AreEqual(Now, replacement.CreatedAt);
            Assert.IsNull(replacement.ResponseStatus);
        }

        Assert.AreEqual("/SDK/webLanguage", _replacements[0].Target);
        Assert.AreEqual("User-Agent: Go-http-client/1.1", _replacements[0].RequestHeaders);
    }

    [TestMethod]
    public async Task RegenerateAsync_ExpiredEntriesOfOnePath_GetOneReplacementFromTheLatest()
    {
        var older = Ready(1, "/SDK/webLanguage");
        var latest = Ready(2, "/SDK/webLanguage");
        older.Status = latest.Status = EntryStatus.Expired;
        latest.KeyHash = older.KeyHash;
        latest.RequestHeaders = "User-Agent: latest";
        Active(older, latest);

        var change = await Service(Viewers.Operator).RegenerateAsync([1, 2], null, default, CancellationToken.None);

        Assert.IsTrue(change.Changed);
        Assert.HasCount(1, _replacements);
        Assert.AreEqual("User-Agent: latest", _replacements[0].RequestHeaders);
        Assert.AreEqual(EntryStatus.Pending, _replacements[0].Status);
    }

    [TestMethod]
    public async Task RegenerateAsync_WhenAnotherChangeGetsThereFirst_IsRefused()
    {
        Active(Ready(1, "/SDK/webLanguage"));
        _entries
            .Setup(x =>
                x.TryReplaceAsync(
                    It.IsAny<IReadOnlyCollection<Entry>>(),
                    It.IsAny<DateTimeOffset>(),
                    It.IsAny<CancellationToken>()
                )
            )
            .ReturnsAsync(false);

        var change = await Service(Viewers.Operator).RegenerateAsync([1], null, default, CancellationToken.None);

        Assert.IsFalse(change.Changed);
        CollectionAssert.AreEqual(new[] { "Entries" }, change.Errors.Keys.ToArray());
        Assert.IsEmpty(change.Ids);
    }

    [TestMethod]
    public async Task RegenerateAsync_WhenEveryEntryHasExpired_ChangesNothing()
    {
        Active();

        var change = await Service(Viewers.Operator).RegenerateAsync([1], null, default, CancellationToken.None);

        Assert.IsFalse(change.Changed);
        CollectionAssert.AreEqual(new[] { "Entries" }, change.Errors.Keys.ToArray());
        _entries.Verify(
            x =>
                x.TryReplaceAsync(
                    It.IsAny<IReadOnlyCollection<Entry>>(),
                    It.IsAny<DateTimeOffset>(),
                    It.IsAny<CancellationToken>()
                ),
            Times.Never
        );
    }

    [TestMethod]
    public async Task ReplaceAsync_InvalidResponse_IsRefusedAndNothingChanges()
    {
        Active(Ready(1, "/"));

        var change = await Service(Viewers.Operator)
            .ReplaceAsync(
                [1],
                new EntryResponseDto(99, [new ResponseHeader { Name = "Content-Length", Value = "5" }], "hello"),
                default,
                CancellationToken.None
            );

        Assert.IsFalse(change.Changed);
        CollectionAssert.AreEquivalent(new[] { "Status", "Headers" }, change.Errors.Keys.ToArray());
        StringAssert.Contains(change.Errors["Headers"], "Content-Length is set by the server");
        _entries.Verify(
            x =>
                x.TryReplaceAsync(
                    It.IsAny<IReadOnlyCollection<Entry>>(),
                    It.IsAny<DateTimeOffset>(),
                    It.IsAny<CancellationToken>()
                ),
            Times.Never
        );
    }

    [TestMethod]
    public async Task ReplaceAsync_StoresTheResponseAsReadyWithADefaultContentType()
    {
        Active(Ready(1, "/.git-credentials"));

        var change = await Service(Viewers.Operator)
            .ReplaceAsync(
                [1],
                new EntryResponseDto(
                    200,
                    [new ResponseHeader { Name = "Server", Value = "nginx/1.18.0" }],
                    "https://deploy:token@github.com"
                ),
                default,
                CancellationToken.None
            );

        Assert.IsTrue(change.Changed);
        var replacement = _replacements.Single();
        Assert.AreEqual(EntryStatus.Ready, replacement.Status);
        Assert.AreEqual(200, replacement.ResponseStatus);
        Assert.AreEqual("https://deploy:token@github.com", replacement.ResponseBody);
        Assert.AreEqual(Now, replacement.GeneratedAt);
        CollectionAssert.AreEqual(
            new[] { "Server: nginx/1.18.0", "Content-Type: text/html; charset=utf-8" },
            replacement.ResponseHeaders.Select(x => $"{x.Name}: {x.Value}").ToArray()
        );
    }

    [TestMethod]
    public async Task CreateAsync_QueuesTheRequestUnderTheTrapsKey()
    {
        var added = Adding(true);

        var change = await Service(Viewers.Operator)
            .CreateAsync(
                new EntryRequestDto(
                    "head",
                    " Camera.Example ",
                    "/SDK/webLanguage",
                    "User-Agent: Go-http-client/1.1\r\n\n  Accept: */*  ",
                    null
                ),
                "Answer as a Hikvision camera",
                default,
                CancellationToken.None
            );

        Assert.IsTrue(change.Changed);
        var entry = added();
        CollectionAssert.AreEqual(new[] { entry.Id }, change.Ids);
        Assert.AreEqual("GET", entry.Method);
        Assert.AreEqual("camera.example", entry.Host);
        CollectionAssert.AreEqual(RequestKey.Create("GET", "camera.example", "/SDK/webLanguage").Hash, entry.KeyHash);
        Assert.AreEqual(EntryStatus.Pending, entry.Status);
        Assert.AreEqual("Answer as a Hikvision camera", entry.Guidance);
        Assert.AreEqual("Go-http-client/1.1", entry.UserAgent);
        Assert.AreEqual("User-Agent: Go-http-client/1.1\nAccept: */*\n", entry.RequestHeaders);
        Assert.AreEqual("operator", entry.ChangedBy);
    }

    [TestMethod]
    [DataRow("/logo.png", null, false)]
    [DataRow("/assets/app", "^/assets/", false)]
    [DataRow("/logo.png", "^/assets/", true)]
    public async Task CreateAsync_StaticPath_IsRefused(string target, string? pattern, bool changed)
    {
        Adding(true);
        _settings
            .Setup(x => x.GetAsync(It.IsAny<string?>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(new Settings { Honeyslop = HoneyslopSettings.Default with { StaticPattern = pattern } });

        var change = await Service(Viewers.Operator)
            .CreateAsync(
                new EntryRequestDto("GET", "camera.example", target, null, null),
                null,
                default,
                CancellationToken.None
            );

        Assert.AreEqual(changed, change.Changed);
    }

    [TestMethod]
    public async Task CreateAsync_WithAResponse_StoresItReady()
    {
        var added = Adding(true);

        var change = await Service(Viewers.Operator)
            .CreateWithResponseAsync(
                new EntryAddressDto("GET", "camera.example", "/SDK/webLanguage"),
                new EntryResponseDto(200, [], "<Language><type>English</type></Language>"),
                default,
                CancellationToken.None
            );

        Assert.IsTrue(change.Changed);
        var entry = added();
        Assert.AreEqual(EntryStatus.Ready, entry.Status);
        Assert.AreEqual(EntryOrigin.Written, entry.Origin);
        Assert.AreEqual("<Language><type>English</type></Language>", entry.ResponseBody);
        Assert.AreEqual("Content-Type", entry.ResponseHeaders.Single().Name);
        Assert.IsNull(entry.RequestHeaders);
    }

    [TestMethod]
    public async Task CreateForStaticWithResponseAsync_StoresAResponseNoRequestFinds()
    {
        var added = Adding(true);

        var change = await Service(Viewers.Operator)
            .CreateForStaticWithResponseAsync(new EntryResponseDto(200, [], "file"), default, CancellationToken.None);
        var first = added();
        await Service(Viewers.Operator)
            .CreateForStaticWithResponseAsync(new EntryResponseDto(200, [], "file"), default, CancellationToken.None);

        Assert.IsTrue(change.Changed);
        Assert.AreEqual((EntryStatus.Ready, "file"), (first.Status, first.ResponseBody));
        Assert.IsTrue(first.ForStatic);
        Assert.IsNull(first.Method ?? first.Host ?? first.Target);
        Assert.HasCount(32, first.KeyHash);
        CollectionAssert.AreNotEqual(first.KeyHash, added().KeyHash);
    }

    [TestMethod]
    public async Task CreateForStaticAsync_QueuesTheCommentAlone()
    {
        var added = Adding(true);

        var change = await Service(Viewers.Operator)
            .CreateForStaticAsync(" a blank page ", default, CancellationToken.None);

        Assert.IsTrue(change.Changed);
        Assert.AreEqual(
            (true, EntryStatus.Pending, "a blank page"),
            (added().ForStatic, added().Status, added().Guidance)
        );
        Assert.IsNull(
            added().Method ?? added().Host ?? added().Target ?? added().RequestHeaders ?? added().RequestBody
        );
    }

    [TestMethod]
    [DataRow(null)]
    [DataRow("  ")]
    public async Task CreateForStaticAsync_WithoutAComment_IsRefused(string? guidance)
    {
        var change = await Service(Viewers.Operator).CreateForStaticAsync(guidance, default, CancellationToken.None);

        Assert.IsFalse(change.Changed);
        Assert.IsTrue(change.Errors.ContainsKey("Guidance"));
    }

    [TestMethod]
    public async Task CreateForStaticAsync_Anonymous_IsDenied()
    {
        await Assert.ThrowsExactlyAsync<AccessDeniedException>(() =>
            Service(ViewerDto.Anonymous)
                .CreateForStaticWithResponseAsync(
                    new EntryResponseDto(200, [], "file"),
                    default,
                    CancellationToken.None
                )
        );
        await Assert.ThrowsExactlyAsync<AccessDeniedException>(() =>
            Service(ViewerDto.Anonymous).CreateForStaticAsync("a blank page", default, CancellationToken.None)
        );
    }

    [TestMethod]
    public async Task RegenerateAsync_EntryForStatic_NeedsAComment()
    {
        var key = EntryKey.ForStatic();
        _entries
            .Setup(x => x.GetChangeableAsync(It.IsAny<IReadOnlyCollection<long>>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync([
                new Entry
                {
                    Id = 4,
                    KeyHash = key.Hash,
                    ForStatic = true,
                    Status = EntryStatus.Ready,
                },
            ]);

        var regenerated = await Service(Viewers.Operator).RegenerateAsync([4], null, default, CancellationToken.None);
        Assert.IsFalse(regenerated.Changed);
        Assert.IsEmpty(_replacements);

        await Service(Viewers.Operator).RegenerateAsync([4], "a blank page", default, CancellationToken.None);
        Assert.AreEqual((true, "a blank page"), (_replacements.Single().ForStatic, _replacements.Single().Guidance));
        _replacements = [];

        await Service(Viewers.Operator)
            .ReplaceAsync([4], new EntryResponseDto(200, [], "new"), default, CancellationToken.None);
        Assert.AreSame(key.Hash, _replacements.Single().KeyHash);
        Assert.IsTrue(_replacements.Single().ForStatic);
    }

    [TestMethod]
    public async Task CreateAsync_InvalidRequest_SaysWhatIsWrongWithEachField()
    {
        var change = await Service(Viewers.Operator)
            .CreateAsync(
                new EntryRequestDto("TRACE", "http://camera.example:80", "/logo.png", "not a header", null),
                null,
                default,
                CancellationToken.None
            );

        Assert.IsFalse(change.Changed);
        CollectionAssert.AreEquivalent(new[] { "Method", "Host", "RequestHeaders" }, change.Errors.Keys.ToArray());
        _entries.Verify(x => x.TryAddAsync(It.IsAny<Entry>(), It.IsAny<CancellationToken>()), Times.Never);
    }

    [TestMethod]
    [DataRow("/logo.png")]
    [DataRow("SDK/webLanguage")]
    [DataRow("/with space")]
    [DataRow("")]
    public void CreateAsync_TargetTheTrapWouldNotGenerateFor_IsRefused(string target)
    {
        var change = Service(Viewers.Operator)
            .CreateAsync(
                new EntryRequestDto("GET", "camera.example", target, null, null),
                null,
                default,
                CancellationToken.None
            )
            .GetAwaiter()
            .GetResult();

        CollectionAssert.AreEqual(new[] { "Target" }, change.Errors.Keys.ToArray());
    }

    [TestMethod]
    public async Task CreateAsync_WhenTheRequestHasAnEntry_PointsToIt()
    {
        Adding(false);
        _entries
            .Setup(x => x.GetByKeyHashOrDefaultAsync(It.IsAny<byte[]>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(Ready(42, "/SDK/webLanguage"));

        var change = await Service(Viewers.Operator)
            .CreateAsync(
                new EntryRequestDto("GET", "camera.example", "/SDK/webLanguage", null, null),
                null,
                default,
                CancellationToken.None
            );

        Assert.IsFalse(change.Changed);
        StringAssert.Contains(change.Errors["Entries"], "42");
        CollectionAssert.AreEqual(new long[] { 42 }, change.Ids);
    }

    [TestMethod]
    public async Task CreateAsync_Anonymous_IsDenied()
    {
        await Assert.ThrowsExactlyAsync<AccessDeniedException>(() =>
            Service(ViewerDto.Anonymous)
                .CreateAsync(
                    new EntryRequestDto("GET", "camera.example", "/", null, null),
                    null,
                    default,
                    CancellationToken.None
                )
        );
    }

    [TestMethod]
    public async Task RegenerateAsync_KeepsTheDelayOfTheEntryItReplaces()
    {
        var current = Ready(1, "/SDK/webLanguage");
        current.ResponseDelayMilliseconds = 30_000;
        Active(current);

        await Service(Viewers.Operator).RegenerateAsync([1], null, default, CancellationToken.None);

        Assert.AreEqual(30_000, _replacements.Single().ResponseDelayMilliseconds);
    }

    [TestMethod]
    public async Task RegenerateAsync_WithServing_ChangesTheReplacementAtOnce()
    {
        NoiseEnabled();
        var current = Ready(1, "/");
        current.ResponseDelayMilliseconds = 30_000;
        current.Noise = NoiseTier.Tier1;
        Active(current);

        await Service(Viewers.Operator)
            .RegenerateAsync([1], null, ServingChange.WithNoise(NoiseTier.Tier2), CancellationToken.None);

        var replacement = _replacements.Single();
        Assert.AreEqual((30_000, NoiseTier.Tier2), (replacement.ResponseDelayMilliseconds, replacement.Noise));
    }

    [TestMethod]
    [DataRow(-1, 1, "ResponseDelayMilliseconds")]
    [DataRow(600_001, 1, "ResponseDelayMilliseconds")]
    [DataRow(100, 0, "Noise")]
    [DataRow(100, 4, "Noise")]
    public async Task WrongServing_ChangesNothingWhateverElseIsAsked(int milliseconds, int tier, string field)
    {
        NoiseEnabled();
        var serving = new ServingChange(
            new Optional<int?>(true, milliseconds),
            new Optional<NoiseTier?>(true, (NoiseTier)tier)
        );
        var response = new EntryResponseDto(200, [], "new");
        var service = Service(Viewers.Operator);

        EntryChangeDto[] changes =
        [
            await service.SetServingAsync([1], serving, CancellationToken.None),
            await service.RegenerateAsync([1], null, serving, CancellationToken.None),
            await service.ReplaceAsync([1], response, serving, CancellationToken.None),
            await service.CreateAsync(
                new EntryRequestDto("GET", "camera.example", "/", null, null),
                null,
                serving,
                CancellationToken.None
            ),
            await service.CreateWithResponseAsync(
                new EntryAddressDto("GET", "camera.example", "/"),
                response,
                serving,
                CancellationToken.None
            ),
            await service.CreateForStaticAsync("a blank page", serving, CancellationToken.None),
            await service.CreateForStaticWithResponseAsync(response, serving, CancellationToken.None),
        ];

        foreach (var change in changes)
            Assert.AreEqual(field, change.Errors.Keys.Single());
        _entries.VerifyNoOtherCalls();
    }

    [TestMethod]
    public async Task SetServingAsync_ReturnsTheEntriesItChanged()
    {
        _entries
            .Setup(x =>
                x.SetServingAsync(
                    It.IsAny<IReadOnlyCollection<long>>(),
                    new Optional<int?>(true, 15),
                    default,
                    Now,
                    It.IsAny<CancellationToken>()
                )
            )
            .ReturnsAsync([2]);

        var change = await Service(Viewers.Operator)
            .SetServingAsync([1, 2], ServingChange.Delay(15), CancellationToken.None);

        Assert.IsTrue(change.Changed);
        CollectionAssert.AreEqual(new long[] { 2 }, change.Ids);
    }

    [TestMethod]
    public async Task SetServingAsync_WhenNothingIsServed_IsRefused()
    {
        _entries
            .Setup(x =>
                x.SetServingAsync(
                    It.IsAny<IReadOnlyCollection<long>>(),
                    It.IsAny<Optional<int?>>(),
                    It.IsAny<Optional<NoiseTier?>>(),
                    It.IsAny<DateTimeOffset>(),
                    It.IsAny<CancellationToken>()
                )
            )
            .ReturnsAsync([]);

        var change = await Service(Viewers.Operator)
            .SetServingAsync([1], ServingChange.Delay(null), CancellationToken.None);

        Assert.AreEqual("Entries", change.Errors.Keys.Single());
    }

    [TestMethod]
    public async Task SetServingAsync_NoiseDefenceOff_RefusesATierButStillClearsOne()
    {
        _entries
            .Setup(x =>
                x.SetServingAsync(
                    It.IsAny<IReadOnlyCollection<long>>(),
                    default,
                    new Optional<NoiseTier?>(true, null),
                    Now,
                    It.IsAny<CancellationToken>()
                )
            )
            .ReturnsAsync([1]);

        var set = await Service(Viewers.Operator)
            .SetServingAsync([1], ServingChange.WithNoise(NoiseTier.Tier1), CancellationToken.None);
        var cleared = await Service(Viewers.Operator)
            .SetServingAsync([1], ServingChange.WithNoise(null), CancellationToken.None);

        Assert.AreEqual("Noise defence is off in the settings.", set.Errors[nameof(Entry.Noise)]);
        Assert.IsTrue(cleared.Changed);
    }

    [TestMethod]
    public async Task SetServingAsync_Anonymous_IsDenied()
    {
        await Assert.ThrowsExactlyAsync<AccessDeniedException>(() =>
            Service(ViewerDto.Anonymous)
                .SetServingAsync([1], ServingChange.WithNoise(NoiseTier.Tier1), CancellationToken.None)
        );
    }

    [TestMethod]
    public async Task ReplaceAsync_HeaderTheTrapCannotSend_IsRefused()
    {
        var change = await Service(Viewers.Operator)
            .ReplaceAsync(
                [1],
                new EntryResponseDto(200, [new ResponseHeader { Name = "X-Place", Value = "caf\u00e9" }], "new"),
                default,
                CancellationToken.None
            );

        Assert.AreEqual("Headers", change.Errors.Keys.Single());
    }

    [TestMethod]
    public async Task RegenerateAsync_Anonymous_IsDenied()
    {
        await Assert.ThrowsExactlyAsync<AccessDeniedException>(() =>
            Service(ViewerDto.Anonymous).RegenerateAsync([1], null, default, CancellationToken.None)
        );
    }

    private Func<Entry> Adding(bool added)
    {
        Entry? captured = null;
        _entries
            .Setup(x => x.TryAddAsync(It.IsAny<Entry>(), It.IsAny<CancellationToken>()))
            .Callback<Entry, CancellationToken>(
                (entry, _) =>
                {
                    entry.Id = 77;
                    captured = entry;
                }
            )
            .ReturnsAsync(added);
        return () => captured ?? throw new AssertFailedException("Nothing was added.");
    }

    [TestMethod]
    [DataRow(false)]
    [DataRow(true)]
    public async Task GetAsync_ShowsWhoChangedTheEntryAndTheCommentOnlyToOperators(bool signedIn)
    {
        var entry = Ready(5, "/index.php");
        entry.ChangedBy = "operator";
        entry.Guidance = "return rendered HTML";
        entry.Origin = EntryOrigin.Guided;
        _entries.Setup(x => x.GetByIdOrDefaultAsync(5, It.IsAny<CancellationToken>())).ReturnsAsync(entry);
        _settings
            .Setup(x => x.GetAsync(It.IsAny<string?>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(new Settings());

        var details = await Service(signedIn ? Viewers.Operator : ViewerDto.Anonymous)
            .GetAsync(5, CancellationToken.None);

        Assert.AreEqual(signedIn ? "operator" : null, details!.Entry.ChangedBy);
        Assert.AreEqual(signedIn ? "return rendered HTML" : null, details.Entry.Guidance);
        Assert.AreEqual(signedIn ? EntryOrigin.Guided : EntryOrigin.Unknown, details.Entry.Origin);
    }

    [TestMethod]
    public async Task ExpireMatchingAsync_PassesTheWholeFilterOn()
    {
        _entries
            .Setup(x =>
                x.ExpireMatchingAsync(
                    "a.example",
                    "/.env",
                    new AnyOf<EntryState>(EntryState.Queued, EntryState.Ready),
                    new AnyOf<EntryOrigin>(EntryOrigin.Generated, EntryOrigin.Fixed),
                    9,
                    Now,
                    It.IsAny<CancellationToken>()
                )
            )
            .ReturnsAsync(3);

        var expired = await Service(Viewers.Operator)
            .ExpireMatchingAsync(
                new EntryFilter(
                    "a.example",
                    "/.env",
                    new AnyOf<EntryState>(EntryState.Ready, EntryState.Queued),
                    new AnyOf<EntryOrigin>(EntryOrigin.Fixed, EntryOrigin.Generated),
                    9
                ),
                CancellationToken.None
            );

        Assert.AreEqual(3, expired);
    }

    [TestMethod]
    public void EntryFilter_WithAHoneytokenOnly_IsNotEmpty()
    {
        Assert.IsTrue(new EntryFilter().IsEmpty);
        Assert.IsFalse(new EntryFilter(HoneytokenId: 9).IsEmpty);
    }

    [TestMethod]
    public async Task GetPageAsync_GuestFiltersByOrigin_IsDenied()
    {
        var query = new EntriesQuery(
            new EntryFilter(Origin: new AnyOf<EntryOrigin>(EntryOrigin.Written, EntryOrigin.Fixed))
        );

        await Assert.ThrowsExactlyAsync<AccessDeniedException>(() =>
            Service(new ViewerDto(null, null, false)).GetPageAsync(query, CancellationToken.None)
        );
    }

    [TestMethod]
    [DataRow(true, "honeyslop", EntryStatus.Ready, true)]
    [DataRow(false, "honeyslop", EntryStatus.Ready, false)]
    [DataRow(true, null, EntryStatus.Ready, false)]
    [DataRow(true, "honeyslop", EntryStatus.Expired, false)]
    public async Task RegenerateWithHoneytokenAsync_OnlyWhatTheModelWroteWhileTurnedOn(
        bool enabled,
        string? model,
        EntryStatus status,
        bool expected
    )
    {
        var entry = Ready(5, "/.env");
        (entry.Model, entry.Status, entry.Guidance) = (model, status, "a Laravel shop");
        _entries.Setup(x => x.GetByIdOrDefaultAsync(5, It.IsAny<CancellationToken>())).ReturnsAsync(entry);
        _settings
            .Setup(x => x.GetAsync(It.IsAny<string?>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(
                new Settings { Honeyslop = HoneyslopSettings.Default with { AutoHoneytokensEnabled = enabled } }
            );
        Active(entry);
        var service = Service(Viewers.Operator);

        var details = await service.GetAsync(5, CancellationToken.None);
        var change = await service.RegenerateWithHoneytokenAsync(5, CancellationToken.None);

        Assert.AreEqual((expected, expected), (details!.CanAddHoneytoken, change.Changed));
        Assert.HasCount(expected ? 1 : 0, _replacements);
        foreach (var replacement in _replacements)
            Assert.AreEqual(
                (EntryStatus.Pending, "a Laravel shop", (string?)null),
                (replacement.Status, replacement.Guidance, replacement.Model)
            );
    }

    [TestMethod]
    public async Task RegenerateWithHoneytokenAsync_Guest_IsDenied()
    {
        await Assert.ThrowsExactlyAsync<AccessDeniedException>(() =>
            Service(ViewerDto.Anonymous).RegenerateWithHoneytokenAsync(5, CancellationToken.None)
        );
    }

    private void Active(params Entry[] entries)
    {
        _entries
            .Setup(x => x.GetChangeableAsync(It.IsAny<IReadOnlyCollection<long>>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(entries);
    }

    private static Entry Ready(long id, string target)
    {
        return new Entry
        {
            Id = id,
            KeyHash = [(byte)id],
            Method = "GET",
            Host = "135.181.59.187",
            Target = target,
            Status = EntryStatus.Ready,
            RequestHeaders = "User-Agent: Go-http-client/1.1",
            ResponseStatus = 404,
            ResponseBody = "404 Not Found",
            Hits = 7,
        };
    }

    private void NoiseEnabled()
    {
        _settings
            .Setup(x => x.GetAsync(It.IsAny<string?>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(new Settings { Honeyslop = HoneyslopSettings.Default with { NoiseEnabled = true } });
    }

    private IEntriesService Service(ViewerDto viewer)
    {
        return new EntriesService(
            _entries.Object,
            Mock.Of<IGenerationOutputStore>(),
            Mock.Of<IClientFavoriteRepository>(),
            Mock.Of<ICountryLookup>(),
            Viewers.Guard(viewer),
            Viewers.ServerTime(Now),
            _settings.Object,
            Microsoft.Extensions.Options.Options.Create(new RequestRules()),
            Microsoft.Extensions.Options.Options.Create(new ResponseDelayOptions())
        );
    }
}
