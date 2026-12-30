using System.Reflection;
using System.Text.Json;
using System.Text.Json.Nodes;
using Honeyslop.Admin.Core.Contracts;
using Honeyslop.Admin.Core.Enums;
using Honeyslop.Admin.Core.Services;
using Honeyslop.Admin.Mcp;
using Honeyslop.Admin.Mcp.Records;
using Honeyslop.Data.Contracts;
using Honeyslop.Data.Entities;
using Honeyslop.Data.Enums;
using ModelContextProtocol;
using Moq;

namespace Honeyslop.Admin.Tests.Mcp;

[TestClass]
public sealed class RecordToolsTests
{
    private static readonly Dictionary<string, string> NoErrors = [];

    private readonly Mock<IEntriesService> _entries = new();
    private readonly Mock<IClientsService> _clients = new();
    private readonly Mock<IRequestsService> _requests = new();
    private readonly Mock<IReportsService> _reports = new();
    private readonly Mock<IBlockedContactsService> _contacts = new();
    private readonly Mock<ISettingsService> _settings = new();

    [TestMethod]
    [DataRow(EntryRecords.About, typeof(EntryRecords.Filters), "All")]
    [DataRow(EntryRecords.About, typeof(EntryRecords.Values), "IsNew")]
    [DataRow(EntryRecords.About, typeof(EntryRecords.ResponseValues), null)]
    [DataRow(ClientRecords.About, typeof(ClientRecords.Filters), null)]
    [DataRow(ClientRecords.About, typeof(ClientRecords.Values), null)]
    [DataRow(RequestRecords.About, typeof(RequestRecords.Filters), null)]
    [DataRow(ReportRecords.About, typeof(ReportRecords.Values), null)]
    [DataRow(ContactRecords.About, typeof(ContactRecords.Filters), null)]
    [DataRow(ContactRecords.About, typeof(ContactRecords.Values), null)]
    public void Reference_NamesEverythingThatIsAccepted(string reference, Type accepted, string? except)
    {
        foreach (var property in accepted.GetProperties().Where(x => x.Name != except))
            Assert.Contains(JsonNamingPolicy.CamelCase.ConvertName(property.Name), reference);
    }

    [TestMethod]
    public async Task GetAsync_Settings_ShowsEverySettingThatCanBeSet()
    {
        Current(HoneyslopSettings.Default with
        {
            UserAgent = "x",
            ResponseDelayMilliseconds = 1,
            StaticExtensions = "x",
            StaticPattern = "x",
            StaticEntryId = 1
        }, "x");

        var shown = await GetAsync(RecordKind.Settings);

        CollectionAssert.AreEquivalent(
            typeof(SettingRecords.Values).GetProperties(BindingFlags.Public | BindingFlags.Instance).Select(x => JsonNamingPolicy.CamelCase.ConvertName(x.Name)).ToArray(),
            shown["settings"]!.AsObject().Select(x => x.Key).ToArray());
    }

    [TestMethod]
    public async Task SetAsync_Settings_ChangesTheGivenOnesAndNullGoesBackToTheDefault()
    {
        var current = HoneyslopSettings.Default with
        {
            UserAgent = "custom",
            ResponseDelayMilliseconds = 9000,
            GenerationWait = TimeSpan.FromMinutes(5),
            StaticPattern = "^/assets/"
        };
        Current(current);
        HoneyslopSettings? saved = null;
        _settings
            .Setup(x => x.SaveAsync(It.IsAny<HoneyslopSettings>(), It.IsAny<CancellationToken>()))
            .Callback<HoneyslopSettings, CancellationToken>((value, _) => saved = value)
            .ReturnsAsync(new SettingsSaveDto(NoErrors, null));

        await SetAsync(RecordKind.Settings, """{"cacheTtlSeconds": 3600, "delayMs": null, "generationWaitSeconds": null, "staticAnswer": "entry", "staticEntryId": "7"}""");

        Assert.AreEqual(current with
        {
            CacheTtl = TimeSpan.FromHours(1),
            ResponseDelayMilliseconds = null,
            GenerationWait = HoneyslopSettings.Default.GenerationWait,
            StaticAnswer = StaticAnswer.Entry,
            StaticEntryId = 7
        }, saved);
        _settings.Verify(x => x.SavePersonalAsync(It.IsAny<string?>(), It.IsAny<CancellationToken>()), Times.Never);
    }

    [TestMethod]
    public async Task SetAsync_SenderNameAlone_LeavesTheSettingsAlone()
    {
        Current(HoneyslopSettings.Default);

        await SetAsync(RecordKind.Settings, """{"senderName": "Blue Team"}""");

        _settings.Verify(x => x.SavePersonalAsync("Blue Team", It.IsAny<CancellationToken>()));
        _settings.Verify(x => x.SaveAsync(It.IsAny<HoneyslopSettings>(), It.IsAny<CancellationToken>()), Times.Never);
    }

    [TestMethod]
    [DataRow("""{"cacheTtl": 5}""", "cacheTtl")]
    [DataRow("""{"cacheTtlSeconds": "soon"}""", "cacheTtlSeconds")]
    public async Task SetAsync_UnknownNameOrValue_SaysWhichAndWhatThereIs(string values, string name)
    {
        var exception = await Assert.ThrowsExactlyAsync<McpException>(() => SetAsync(RecordKind.Settings, values));

        Assert.Contains($"cannot take {name}", exception.Message);
        Assert.Contains(SettingRecords.About, exception.Message);
    }

    [TestMethod]
    public async Task SetAsync_NewEntry_PassesTheRequestAndTheGuidance()
    {
        _entries
            .Setup(x => x.CreateAsync(It.IsAny<EntryRequestDto>(), It.IsAny<string?>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(new EntryChangeDto(NoErrors, [5]));
        _entries
            .Setup(x => x.SetResponseDelayAsync(It.IsAny<IReadOnlyCollection<long>>(), 1500, It.IsAny<CancellationToken>()))
            .ReturnsAsync(new EntryChangeDto(NoErrors, [5]));

        await SetAsync(RecordKind.Entries, """{"method": "POST", "host": "a.example", "path": "/login", "requestHeaders": {"Accept": "*/*"}, "requestBody": {"a": 1}, "guidance": "GitLab", "delayMs": 1500}""");

        _entries.Verify(x => x.CreateAsync(new EntryRequestDto("POST", "a.example", "/login", "Accept: */*", """{"a":1}"""), "GitLab", It.IsAny<CancellationToken>()));
        _entries.Verify(x => x.SetResponseDelayAsync(new long[] { 5 }, 1500, It.IsAny<CancellationToken>()));
    }

    [TestMethod]
    public async Task SetAsync_NewEntryForStaticFiles_TakesAResponseOrGuidance()
    {
        _entries.Setup(x => x.CreateForStaticAsync("404", It.IsAny<CancellationToken>())).ReturnsAsync(new EntryChangeDto(NoErrors, [5]));
        _entries.Setup(x => x.CreateForStaticWithResponseAsync(It.IsAny<EntryResponseDto>(), It.IsAny<CancellationToken>())).ReturnsAsync(new EntryChangeDto(NoErrors, [6]));

        await SetAsync(RecordKind.Entries, """{"static": true, "guidance": "404"}""");
        await SetAsync(RecordKind.Entries, """{"static": true, "response": {"status": 403, "headers": {"X-Cache": "MISS"}, "body": "no"}}""");

        _entries.Verify(x => x.CreateForStaticAsync("404", It.IsAny<CancellationToken>()));
        _entries.Verify(x => x.CreateForStaticWithResponseAsync(
            It.Is<EntryResponseDto>(y => y.Status == 403 && y.Body == "no" && y.Headers.Single().Name == "X-Cache" && y.Headers.Single().Value == "MISS"),
            It.IsAny<CancellationToken>()));
    }

    [TestMethod]
    [DataRow("""{}""", null, null)]
    [DataRow("""{"state": "Ready"}""", "[1]", null)]
    [DataRow("""{"state": "Expired"}""", null, null)]
    [DataRow("""{"state": "Expired"}""", null, "{}")]
    [DataRow("""{"state": "Expired"}""", null, """{"host": "a", "all": true}""")]
    [DataRow("""{"state": "Expired"}""", "[1]", """{"all": true}""")]
    [DataRow("""{"response": {"status": 200, "body": ""}, "guidance": "x"}""", "[1]", null)]
    [DataRow("""{"response": {"body": "x"}}""", "[1]", null)]
    [DataRow("""{"host": "b"}""", "[1]", null)]
    [DataRow("""{"host": "b", "guidance": "x"}""", null, null)]
    [DataRow("""{"static": true, "host": "b", "guidance": "x"}""", null, null)]
    [DataRow("""{"method": "GET", "host": "b", "path": "/", "requestBody": "x", "response": {"status": 200, "body": ""}}""", null, null)]
    public async Task SetAsync_EntriesThatDoNotAddUp_ChangeNothing(string values, string? ids, string? filter)
    {
        var exception = await Assert.ThrowsExactlyAsync<McpException>(() => SetAsync(RecordKind.Entries, values, ids, filter));

        Assert.Contains(EntryRecords.About, exception.Message);
        _entries.VerifyNoOtherCalls();
    }

    [TestMethod]
    public async Task SetAsync_ExpiredByFilter_NeedsAllSpelledOutForEveryEntry()
    {
        _entries.Setup(x => x.ExpireMatchingAsync(It.IsAny<EntryFilter>(), It.IsAny<CancellationToken>())).ReturnsAsync(7);

        var some = await SetAsync(RecordKind.Entries, """{"state": "Expired"}""", filter: """{"path": "/old/"}""");
        await SetAsync(RecordKind.Entries, """{"state": "Expired"}""", filter: """{"all": true}""");

        Assert.AreEqual(7, (int)some["expired"]!);
        _entries.Verify(x => x.ExpireMatchingAsync(new EntryFilter(null, "/old/", null), It.IsAny<CancellationToken>()), Times.Once);
        _entries.Verify(x => x.ExpireMatchingAsync(new EntryFilter(), It.IsAny<CancellationToken>()), Times.Once);
    }

    [TestMethod]
    public async Task SetAsync_Response_ShowsWhichEntryTheNewOneReplaces()
    {
        Known(new Entry { Id = 3, KeyHash = [1], Status = EntryStatus.Ready });
        Known(new Entry { Id = 9, KeyHash = [1], Status = EntryStatus.Ready });
        _entries
            .Setup(x => x.ReplaceAsync(It.IsAny<IReadOnlyCollection<long>>(), It.IsAny<EntryResponseDto>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(new EntryChangeDto(NoErrors, [9]));

        var changed = await SetAsync(RecordKind.Entries, """{"response": {"status": 200, "body": "new"}}""", "[\"3\"]");

        Assert.AreEqual((9L, 3L), ((long)Cell(changed, "id")!, (long)Cell(changed, "replaces")!));
    }

    [TestMethod]
    public async Task SetAsync_RefusedAfterAPart_SaysWhatWasDone()
    {
        _entries
            .Setup(x => x.ReplaceAsync(It.IsAny<IReadOnlyCollection<long>>(), It.IsAny<EntryResponseDto>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(new EntryChangeDto(NoErrors, [9]));
        _entries
            .Setup(x => x.SetNoiseAsync(It.IsAny<IReadOnlyCollection<long>>(), NoiseTier.Tier2, It.IsAny<CancellationToken>()))
            .ReturnsAsync(new EntryChangeDto(new Dictionary<string, string> { ["Noise"] = "Off." }, []));

        var exception = await Assert.ThrowsExactlyAsync<McpException>(() => SetAsync(RecordKind.Entries, """{"response": {"status": 200, "body": "new"}, "noise": "Tier2"}""", "[3]"));

        Assert.AreEqual("The responses were replaced by entries 9. The rest was not: Noise: Off.", exception.Message);
    }

    [TestMethod]
    public async Task GetAsync_Entries_ListsThemWithoutTheirBodies()
    {
        _entries
            .Setup(x => x.GetPageAsync(It.IsAny<EntriesQuery>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(new EntriesPageDto(new EntryTotals(), new PagedDto<Entry>([new Entry { Id = 3, KeyHash = [1], Status = EntryStatus.Ready, ResponseBody = "secret" }], 3, 0, 1), DateTimeOffset.UnixEpoch));

        var page = await GetAsync(RecordKind.Entries, filter: """{"state": "ready"}""", sort: "-hits", limit: 1);

        _entries.Verify(x => x.GetPageAsync(new EntriesQuery(new EntryFilter(null, null, EntryState.Ready), new Sorting<EntryColumn>(EntryColumn.Hits, SortDirection.Desc), 0, 1), It.IsAny<CancellationToken>()));
        Assert.DoesNotContain("secret", page.ToJsonString());
        Assert.AreEqual(6, (int)Cell(page["entries"]!, "size")!);
        Assert.AreEqual("page 1 of 0-2 is next", (string)page["entries"]!["more"]!);
    }

    [TestMethod]
    public async Task GetAsync_Requests_PassesEveryFilterAndTheSortThrough()
    {
        _requests
            .Setup(x => x.GetPageAsync(It.IsAny<RequestsQuery>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(new RequestsPageDto(new PagedDto<RequestRecord>([], 0, 0, 100), new Dictionary<string, CountryDto>(), new Dictionary<string, int>(), new Dictionary<string, int>(), [], DateTimeOffset.UnixEpoch));
        var since = new DateTimeOffset(2026, 11, 1, 0, 0, 0, TimeSpan.Zero);

        await GetAsync(
            RecordKind.Requests,
            filter: """{"client": "192.0.2.1", "host": "h", "path": "/p", "method": "POST", "userAgent": "curl", "outcome": "Hit", "entry": 4, "since": "2026-11-01T00:00:00Z", "until": "2026-11-02T00:00:00Z"}""",
            sort: "-durationMs",
            page: 2);

        _requests.Verify(x => x.GetPageAsync(
            new RequestsQuery(
                new RequestFilter("192.0.2.1", "h", "/p", RequestOutcome.Hit, 4, null, "POST", "curl", since, since.AddDays(1)),
                new Sorting<RequestColumn>(RequestColumn.Duration, SortDirection.Desc),
                2,
                RecordQuery.DefaultLimit),
            It.IsAny<CancellationToken>()));
    }

    [TestMethod]
    public async Task SetAsync_Client_ChangesOnlyWhatIsGivenAndNullClears()
    {
        _clients.Setup(x => x.GetAsync("192.0.2.1", It.IsAny<CancellationToken>())).ReturnsAsync(new ClientDto("192.0.2.1", null, null, null, null, null, false, null, false));
        _clients.Setup(x => x.SetResponseDelayAsync("192.0.2.1", null, It.IsAny<CancellationToken>())).ReturnsAsync(new ClientDelayChangeDto(NoErrors, null));

        await SetAsync(RecordKind.Clients, """{"delayMs": null}""", "[\"192.0.2.1\"]");

        _clients.Verify(x => x.SetResponseDelayAsync("192.0.2.1", null, It.IsAny<CancellationToken>()), Times.Once);
        _clients.Verify(x => x.GetAsync("192.0.2.1", It.IsAny<CancellationToken>()));
        _clients.VerifyNoOtherCalls();
    }

    [TestMethod]
    [DataRow("""{"delayMs": 5}""", """{"all": true}""")]
    [DataRow("""{"favorite": true}""", """{"all": true}""")]
    [DataRow("""{"delayMs": null}""", "{}")]
    [DataRow("""{}""", """{"all": true}""")]
    public async Task SetAsync_EveryClient_OnlyClearsDelays(string values, string filter)
    {
        await Assert.ThrowsExactlyAsync<McpException>(() => SetAsync(RecordKind.Clients, values, filter: filter));

        _clients.VerifyNoOtherCalls();
    }

    [TestMethod]
    public async Task SetAsync_Report_IsSentOnlyWhenAskedOutright()
    {
        _clients.Setup(x => x.ReportAsync("192.0.2.1", "SOC", It.IsAny<CancellationToken>())).ReturnsAsync(new ReportRequestDto(ReportOutcome.Queued, 4));

        await Assert.ThrowsExactlyAsync<McpException>(() => SetAsync(RecordKind.Reports, """{"senderName": "SOC"}""", "[\"192.0.2.1\"]"));
        var sent = await SetAsync(RecordKind.Reports, """{"send": true, "senderName": "SOC"}""", "[\"192.0.2.1\"]");

        Assert.AreEqual((4, "Queued"), ((int)sent[0]!["reportId"]!, (string)sent[0]!["outcome"]!));
        _clients.Verify(x => x.ReportAsync("192.0.2.1", "SOC", It.IsAny<CancellationToken>()), Times.Once);
    }

    [TestMethod]
    public async Task SetAsync_Contacts_BlocksAndUnblocks()
    {
        _contacts.Setup(x => x.BlockAsync(It.IsAny<IReadOnlyCollection<string>>(), "bounces", It.IsAny<CancellationToken>())).ReturnsAsync(new ContactsChangeDto(NoErrors, 1));
        _contacts.Setup(x => x.UnblockAsync(It.IsAny<IReadOnlyCollection<string>>(), It.IsAny<CancellationToken>())).ReturnsAsync(new ContactsChangeDto(NoErrors, 1));

        await SetAsync(RecordKind.Contacts, """{"blocked": true, "note": "bounces"}""", "[\"abuse@a.example\"]");
        await SetAsync(RecordKind.Contacts, """{"blocked": false}""", "[\"@b.example\"]");

        _contacts.Verify(x => x.BlockAsync(new[] { "abuse@a.example" }, "bounces", It.IsAny<CancellationToken>()));
        _contacts.Verify(x => x.UnblockAsync(new[] { "@b.example" }, It.IsAny<CancellationToken>()));
    }

    [TestMethod]
    public async Task SetAsync_TheRequestLog_IsReadOnly()
    {
        await Assert.ThrowsExactlyAsync<McpException>(() => SetAsync(RecordKind.Requests, """{"host": "x"}""", "[1]"));
    }

    private void Known(Entry entry)
    {
        _entries
            .Setup(x => x.GetAsync(entry.Id, It.IsAny<CancellationToken>()))
            .ReturnsAsync(new EntryDetailsDto(entry, null, false, null, null, 0, false, DateTimeOffset.UnixEpoch));
    }

    private void Current(HoneyslopSettings settings, string? senderName = null)
    {
        _settings
            .Setup(x => x.GetAsync(It.IsAny<CancellationToken>()))
            .ReturnsAsync(new SettingsDto(settings, "default", 0, "x", null, null, senderName));
    }

    private async Task<JsonNode> GetAsync(RecordKind what, string? filter = null, string? sort = null, int limit = RecordQuery.DefaultLimit, int page = 0)
    {
        return JsonNode.Parse(await Tools().GetAsync(what, filter: Json(filter), sort: sort, limit: limit, page: page))!;
    }

    private async Task<JsonNode> SetAsync(RecordKind what, string values, string? ids = null, string? filter = null)
    {
        return JsonNode.Parse(await Tools().SetAsync(what, Json(values)!, ids is null ? null : JsonSerializer.Deserialize<JsonElement[]>(ids), Json(filter)))!;
    }

    private RecordTools Tools()
    {
        return new RecordTools(
        [
            new EntryRecords(_entries.Object),
            new ClientRecords(_clients.Object),
            new RequestRecords(_requests.Object),
            new ReportRecords(_reports.Object, _clients.Object),
            new ContactRecords(_contacts.Object, _reports.Object),
            new SettingRecords(_settings.Object)
        ]);
    }

    private static JsonObject? Json(string? text)
    {
        return text is null ? null : JsonNode.Parse(text)!.AsObject();
    }

    private static JsonNode? Cell(JsonNode table, string column)
    {
        return table["rows"]![0]![table["columns"]!.AsArray().Select(x => (string)x!).ToList().IndexOf(column)];
    }
}
