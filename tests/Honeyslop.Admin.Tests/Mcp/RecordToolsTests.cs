using System.Reflection;
using System.Text.Json;
using System.Text.Json.Nodes;
using Honeyslop.Admin.Core.Contracts;
using Honeyslop.Admin.Core.Enums;
using Honeyslop.Admin.Core.Services;
using Honeyslop.Admin.Mcp;
using Honeyslop.Admin.Mcp.Records;
using Honeyslop.Admin.Views.Internals;
using Honeyslop.Common;
using Honeyslop.Data.Contracts;
using Honeyslop.Data.Entities;
using Honeyslop.Data.Enums;
using Honeyslop.Data.Honeytokens;
using Honeyslop.Data.Responses;
using ModelContextProtocol;
using ModelContextProtocol.Protocol;
using Moq;

namespace Honeyslop.Admin.Tests.Mcp;

[TestClass]
public sealed class RecordToolsTests
{
    private static readonly Dictionary<string, string> NoErrors = [];

    private readonly Mock<IEntriesService> _entries = new();
    private readonly Mock<IClientsService> _clients = new();
    private readonly Mock<IRequestsService> _requests = new();
    private readonly Mock<IHoneytokensService> _honeytokens = new();
    private readonly Mock<IReportsService> _reports = new();
    private readonly Mock<IBlockedContactsService> _contacts = new();
    private readonly Mock<ISettingsService> _settings = new();
    private readonly Mock<INotedTexts> _texts = new();

    public RecordToolsTests()
    {
        var nothing = new TextNotesDto([], []);
        _texts.Setup(x => x.Note(It.IsAny<string?>())).Returns(nothing);
        _texts.Setup(x => x.Note(It.IsAny<string?>(), It.IsAny<HoneytokenFields>())).Returns(nothing);
        _texts.Setup(x => x.NoteTarget(It.IsAny<string>())).Returns(nothing);
        _texts.Setup(x => x.GetHoneytokensAsync(It.IsAny<CancellationToken>())).ReturnsAsync([]);
        _honeytokens
            .Setup(x => x.NoteTextsAsync(It.IsAny<long?>(), It.IsAny<long?>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(_texts.Object);
        _honeytokens.Setup(x => x.GetFoundAsync(It.IsAny<long>(), It.IsAny<CancellationToken>())).ReturnsAsync([]);
    }

    [TestMethod]
    [DataRow(EntryRecords.Readable, typeof(EntryRecords.Filters), "All")]
    [DataRow(EntryRecords.Writable, typeof(EntryRecords.Values), "IsNew")]
    [DataRow(EntryRecords.Writable, typeof(EntryRecords.ResponseValues), null)]
    [DataRow(ClientRecords.Readable, typeof(ClientRecords.Filters), null)]
    [DataRow(ClientRecords.Writable, typeof(ClientRecords.Values), null)]
    [DataRow(TokenRecords.Readable, typeof(TokenRecords.Filters), null)]
    [DataRow(TokenRecords.Writable, typeof(TokenRecords.Values), null)]
    [DataRow(RequestRecords.Readable, typeof(RequestRecords.Filters), null)]
    [DataRow(ReportRecords.Writable, typeof(ReportRecords.Values), null)]
    [DataRow(ContactRecords.Readable, typeof(ContactRecords.Filters), null)]
    [DataRow(ContactRecords.Writable, typeof(ContactRecords.Values), null)]
    public void Reference_NamesEverythingThatIsAccepted(string reference, Type accepted, string? except)
    {
        foreach (var property in accepted.GetProperties().Where(x => x.Name != except))
            Assert.Contains(JsonNamingPolicy.CamelCase.ConvertName(property.Name), reference);
    }

    [TestMethod]
    public async Task GetAsync_Settings_ShowsEverySettingThatCanBeSet()
    {
        Current(
            HoneyslopSettings.Default with
            {
                UserAgent = "x",
                ResponseDelayMilliseconds = 1,
                StaticExtensions = "x",
                StaticPattern = "x",
                StaticEntryId = 1,
            },
            "x"
        );

        var shown = await GetAsync(RecordKind.Settings);

        CollectionAssert.AreEquivalent(
            typeof(SettingRecords.Values)
                .GetProperties(BindingFlags.Public | BindingFlags.Instance)
                .Select(x => JsonNamingPolicy.CamelCase.ConvertName(x.Name))
                .ToArray(),
            shown["settings"]!.AsObject().Select(x => x.Key).ToArray()
        );
    }

    [TestMethod]
    public async Task SetAsync_Settings_ChangesTheGivenOnesAndNullGoesBackToTheDefault()
    {
        var current = HoneyslopSettings.Default with
        {
            UserAgent = "custom",
            ResponseDelayMilliseconds = 9000,
            GenerationWait = TimeSpan.FromMinutes(5),
            StaticPattern = "^/assets/",
        };
        Current(current);
        HoneyslopSettings? saved = null;
        _settings
            .Setup(x => x.SaveAsync(It.IsAny<HoneyslopSettings>(), It.IsAny<CancellationToken>()))
            .Callback<HoneyslopSettings, CancellationToken>((value, _) => saved = value)
            .ReturnsAsync(new SettingsSaveDto(NoErrors, null));

        var answer = await SetAsync(
            RecordKind.Settings,
            """{"cacheTtlSeconds": 3600, "delayMs": null, "generationWaitSeconds": null, "staticAnswer": "entry", "staticEntryId": "7"}"""
        );

        Assert.AreEqual(
            current with
            {
                CacheTtl = TimeSpan.FromHours(1),
                ResponseDelayMilliseconds = null,
                GenerationWait = HoneyslopSettings.Default.GenerationWait,
                StaticAnswer = StaticAnswer.Entry,
                StaticEntryId = 7,
            },
            saved
        );
        Assert.AreEqual("9000", answer["saved"]!["delayMs"]!.ToJsonString());
        _settings.Verify(x => x.SavePersonalAsync(It.IsAny<string?>(), It.IsAny<CancellationToken>()), Times.Never);
    }

    [TestMethod]
    public async Task SetAsync_SettingCleared_SaysWhatItFallsBackTo()
    {
        Current(HoneyslopSettings.Default);
        _settings
            .Setup(x => x.SaveAsync(It.IsAny<HoneyslopSettings>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(new SettingsSaveDto(NoErrors, null));

        var answer = await SetAsync(RecordKind.Settings, """{"userAgent": null, "cacheTtlSeconds": 0}""");

        Assert.AreEqual(
            """{"saved":{"cacheTtlSeconds":0,"userAgent":null},"nullMeans":{"userAgent":"default"}}""",
            answer.ToJsonString()
        );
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
        Assert.Contains(SettingRecords.Writable, exception.Message);
    }

    [TestMethod]
    public async Task SetAsync_NewEntry_PassesTheRequestAndTheGuidance()
    {
        _entries
            .Setup(x =>
                x.CreateAsync(
                    It.IsAny<EntryRequestDto>(),
                    It.IsAny<string?>(),
                    It.IsAny<ServingChange>(),
                    It.IsAny<CancellationToken>()
                )
            )
            .ReturnsAsync(new EntryChangeDto(NoErrors, [5]));

        await SetAsync(
            RecordKind.Entries,
            """{"method": "POST", "host": "a.example", "path": "/login", "requestHeaders": {"Accept": "*/*"}, "requestBody": {"a": 1}, "guidance": "GitLab", "delayMs": 1500}"""
        );

        _entries.Verify(x =>
            x.CreateAsync(
                new EntryRequestDto("POST", "a.example", "/login", "Accept: */*", """{"a":1}"""),
                "GitLab",
                ServingChange.Delay(1500),
                It.IsAny<CancellationToken>()
            )
        );
    }

    [TestMethod]
    public async Task SetAsync_NewEntryForStaticFiles_TakesAResponseOrGuidance()
    {
        _entries
            .Setup(x => x.CreateForStaticAsync("404", default, It.IsAny<CancellationToken>()))
            .ReturnsAsync(new EntryChangeDto(NoErrors, [5]));
        _entries
            .Setup(x =>
                x.CreateForStaticWithResponseAsync(
                    It.IsAny<EntryResponseDto>(),
                    It.IsAny<ServingChange>(),
                    It.IsAny<CancellationToken>()
                )
            )
            .ReturnsAsync(new EntryChangeDto(NoErrors, [6]));

        await SetAsync(RecordKind.Entries, """{"static": true, "guidance": "404"}""");
        await SetAsync(
            RecordKind.Entries,
            """{"static": true, "response": {"status": 403, "headers": {"X-Cache": "MISS"}, "body": "no"}}"""
        );

        _entries.Verify(x => x.CreateForStaticAsync("404", default, It.IsAny<CancellationToken>()));
        _entries.Verify(x =>
            x.CreateForStaticWithResponseAsync(
                It.Is<EntryResponseDto>(y =>
                    y.Status == 403
                    && y.Body == "no"
                    && y.Headers.Single().Name == "X-Cache"
                    && y.Headers.Single().Value == "MISS"
                ),
                default,
                It.IsAny<CancellationToken>()
            )
        );
    }

    [TestMethod]
    [DataRow("""{}""", null, null)]
    [DataRow("""{"state": "Ready"}""", "[1]", null)]
    [DataRow("""{"state": "Expired"}""", null, null)]
    [DataRow("""{"state": "Expired"}""", null, "{}")]
    [DataRow("""{"state": "Expired"}""", null, """{"host": "a", "all": true}""")]
    [DataRow("""{"state": "Expired"}""", null, """{"ids": [1], "all": true}""")]
    [DataRow("""{"state": "Expired"}""", null, """{"ids": [1], "host": "a"}""")]
    [DataRow("""{"state": "Expired"}""", null, """{"ids": [], "all": null}""")]
    [DataRow("""{"state": "Expired"}""", null, """{"ids": null}""")]
    [DataRow("""{"state": "Expired"}""", null, """{"ids": 1}""")]
    [DataRow("""{"state": "Expired"}""", null, """{"ids": [null]}""")]
    [DataRow("""{"response": {"status": 200, "body": ""}, "guidance": "x"}""", "[1]", null)]
    [DataRow("""{"response": {"body": "x"}}""", "[1]", null)]
    [DataRow("""{"host": "b"}""", "[1]", null)]
    [DataRow("""{"host": "b", "guidance": "x"}""", null, null)]
    [DataRow("""{"static": true, "host": "b", "guidance": "x"}""", null, null)]
    [DataRow(
        """{"method": "GET", "host": "b", "path": "/", "requestBody": "x", "response": {"status": 200, "body": ""}}""",
        null,
        null
    )]
    public async Task SetAsync_EntriesThatDoNotAddUp_ChangeNothing(string values, string? ids, string? filter)
    {
        var exception = await Assert.ThrowsExactlyAsync<McpException>(() =>
            SetAsync(RecordKind.Entries, values, ids, filter)
        );

        Assert.Contains(EntryRecords.Writable, exception.Message);
        _entries.VerifyNoOtherCalls();
    }

    [TestMethod]
    public async Task SetAsync_ExpiredByFilter_NeedsAllSpelledOutForEveryEntry()
    {
        _entries
            .Setup(x => x.ExpireMatchingAsync(It.IsAny<EntryFilter>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(7);

        var some = await SetAsync(RecordKind.Entries, """{"state": "Expired"}""", filter: """{"path": "/old/"}""");
        await SetAsync(RecordKind.Entries, """{"state": "Expired"}""", filter: """{"all": true}""");

        Assert.AreEqual(7, (int)some["expired"]!);
        _entries.Verify(
            x => x.ExpireMatchingAsync(new EntryFilter(null, "/old/", null), It.IsAny<CancellationToken>()),
            Times.Once
        );
        _entries.Verify(x => x.ExpireMatchingAsync(new EntryFilter(), It.IsAny<CancellationToken>()), Times.Once);
    }

    [TestMethod]
    public async Task SetAsync_Response_ShowsWhichEntryTheNewOneReplaces()
    {
        Known(
            new Entry
            {
                Id = 3,
                KeyHash = [1],
                Status = EntryStatus.Ready,
            }
        );
        Known(
            new Entry
            {
                Id = 9,
                KeyHash = [1],
                Status = EntryStatus.Ready,
            }
        );
        _entries
            .Setup(x =>
                x.ReplaceAsync(
                    It.IsAny<IReadOnlyCollection<long>>(),
                    It.IsAny<EntryResponseDto>(),
                    It.IsAny<ServingChange>(),
                    It.IsAny<CancellationToken>()
                )
            )
            .ReturnsAsync(new EntryChangeDto(NoErrors, [9]));

        var changed = await SetAsync(RecordKind.Entries, """{"response": {"status": 200, "body": "new"}}""", "[\"3\"]");

        Assert.AreEqual((9L, 3L), ((long)Cell(changed, "id")!, (long)Cell(changed, "replaces")!));
    }

    [TestMethod]
    public async Task SetAsync_ResponseAndServing_GoInOneCall_AndARefusalNamesTheFieldsOfTheCall()
    {
        Known(
            new Entry
            {
                Id = 3,
                KeyHash = [1],
                Status = EntryStatus.Ready,
            }
        );
        var serving = new ServingChange(
            new Optional<int?>(true, 600_001),
            new Optional<NoiseTier?>(true, NoiseTier.Tier2)
        );
        _entries
            .Setup(x =>
                x.ReplaceAsync(
                    It.IsAny<IReadOnlyCollection<long>>(),
                    It.IsAny<EntryResponseDto>(),
                    serving,
                    It.IsAny<CancellationToken>()
                )
            )
            .ReturnsAsync(
                new EntryChangeDto(
                    new Dictionary<string, string> { ["ResponseDelayMilliseconds"] = "Too long.", ["Noise"] = "Off." },
                    []
                )
            );

        var exception = await Assert.ThrowsExactlyAsync<McpException>(() =>
            SetAsync(
                RecordKind.Entries,
                """{"response": {"status": 200, "body": "new"}, "noise": "Tier2", "delayMs": 600001}""",
                "[3]"
            )
        );

        Assert.AreEqual("delayMs: Too long. noise: Off. Nothing was changed.", exception.Message);
        _entries.Verify(
            x =>
                x.SetServingAsync(
                    It.IsAny<IReadOnlyCollection<long>>(),
                    It.IsAny<ServingChange>(),
                    It.IsAny<CancellationToken>()
                ),
            Times.Never
        );
    }

    [TestMethod]
    public async Task GetAsync_Entries_ListsThemWithoutTheirBodies()
    {
        _entries
            .Setup(x => x.GetPageAsync(It.IsAny<EntriesQuery>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(
                new EntriesPageDto(
                    new EntryTotals(),
                    new PagedDto<Entry>(
                        [
                            new Entry
                            {
                                Id = 3,
                                KeyHash = [1],
                                Status = EntryStatus.Ready,
                                ResponseBody = "secret",
                            },
                        ],
                        3,
                        0,
                        1
                    ),
                    DateTimeOffset.UnixEpoch
                )
            );

        var page = await GetAsync(RecordKind.Entries, filter: """{"state": "ready"}""", sort: "-hits", limit: 1);

        _entries.Verify(x =>
            x.GetPageAsync(
                new EntriesQuery(
                    new EntryFilter(null, null, EntryState.Ready),
                    new Sorting<EntryColumn>(EntryColumn.Hits, SortDirection.Desc),
                    0,
                    1
                ),
                It.IsAny<CancellationToken>()
            )
        );
        Assert.DoesNotContain("secret", page.ToJsonString());
        Assert.AreEqual(6, (int)Cell(page["entries"]!, "size")!);
        Assert.AreEqual("page 1 of 0-2 is next", (string)page["entries"]!["more"]!);
    }

    [TestMethod]
    public async Task GetAsync_Requests_PassesEveryFilterAndTheSortThrough()
    {
        _requests
            .Setup(x => x.GetPageAsync(It.IsAny<RequestsQuery>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(
                new RequestsPageDto(
                    new PagedDto<RequestRecord>([], 0, 0, 100),
                    new Dictionary<string, CountryDto>(),
                    new Dictionary<string, int>(),
                    new Dictionary<string, int>(),
                    [],
                    new Dictionary<long, RequestHoneytokenDto[]>(),
                    DateTimeOffset.UnixEpoch
                )
            );
        var since = new DateTimeOffset(2026, 11, 1, 0, 0, 0, TimeSpan.Zero);

        await GetAsync(
            RecordKind.Requests,
            filter: """{"client": "192.0.2.1", "host": "h", "path": "/p", "method": "POST", "userAgent": "curl", "outcome": "Hit,Noise", "entry": 4, "since": "2026-11-01T00:00:00Z", "until": "2026-11-02T00:00:00Z"}""",
            sort: "-durationMs",
            page: 2
        );

        _requests.Verify(x =>
            x.GetPageAsync(
                new RequestsQuery(
                    new RequestFilter(
                        "192.0.2.1",
                        "h",
                        "/p",
                        new AnyOf<RequestOutcome>(RequestOutcome.Hit, RequestOutcome.Noise),
                        4,
                        null,
                        "POST",
                        "curl",
                        since,
                        since.AddDays(1)
                    ),
                    new Sorting<RequestColumn>(RequestColumn.Duration, SortDirection.Desc),
                    2,
                    RecordQuery.DefaultLimit
                ),
                It.IsAny<CancellationToken>()
            )
        );
    }

    [TestMethod]
    [DataRow("\"Queued,ready\"", EntryState.Queued, EntryState.Ready)]
    [DataRow("[\"Ready\", \"Queued\"]", EntryState.Queued, EntryState.Ready)]
    [DataRow("\"\"")]
    [DataRow("[]")]
    [DataRow("null")]
    public async Task SetAsync_EntriesInAnyOfTheStates_PassesThemThrough(string state, params EntryState[] states)
    {
        await SetAsync(
            RecordKind.Entries,
            """{"state": "Expired"}""",
            filter: $$"""{"host": "h", "state": {{state}}, "origin": "Guided, Written"}"""
        );

        _entries.Verify(x =>
            x.ExpireMatchingAsync(
                new EntryFilter(
                    "h",
                    null,
                    states.Length > 0 ? new AnyOf<EntryState>(states) : null,
                    new AnyOf<EntryOrigin>(EntryOrigin.Written, EntryOrigin.Guided)
                ),
                It.IsAny<CancellationToken>()
            )
        );
    }

    [TestMethod]
    [DataRow("\"Ready,Gone\"")]
    [DataRow("[\"Ready\", \"Gone\"]")]
    [DataRow("[null]")]
    [DataRow("\"1\"")]
    [DataRow("1")]
    public async Task GetAsync_UnknownStateAmongSeveral_IsRefused(string state)
    {
        var exception = await Assert.ThrowsExactlyAsync<McpException>(() =>
            GetAsync(RecordKind.Entries, filter: $$"""{"state": {{state}}}""")
        );

        Assert.Contains("The filter cannot take state", exception.Message);
    }

    [TestMethod]
    public async Task SetAsync_Client_ChangesOnlyWhatIsGivenAndNullClears()
    {
        _clients
            .Setup(x => x.GetAsync("192.0.2.1", It.IsAny<CancellationToken>()))
            .ReturnsAsync(new ClientDto("192.0.2.1", null, null, null, null, null, false, null, false));
        _clients
            .Setup(x => x.SetAsync("192.0.2.1", ServingChange.Delay(null), null, It.IsAny<CancellationToken>()))
            .ReturnsAsync(new ClientChangeDto(NoErrors));

        await SetAsync(RecordKind.Clients, """{"delayMs": null}""", "[\"192.0.2.1\"]");

        _clients.Verify(
            x => x.SetAsync("192.0.2.1", ServingChange.Delay(null), null, It.IsAny<CancellationToken>()),
            Times.Once
        );
        _clients.Verify(x => x.GetAsync("192.0.2.1", It.IsAny<CancellationToken>()));
        _clients.VerifyNoOtherCalls();
    }

    [TestMethod]
    public async Task SetAsync_SomeClientsUnknown_SaysWhichAndWritesNothingForThem()
    {
        _clients
            .Setup(x => x.GetAsync("192.0.2.1", It.IsAny<CancellationToken>()))
            .ReturnsAsync(new ClientDto("192.0.2.1", null, null, null, null, null, false, null, false));
        _clients
            .Setup(x => x.SetAsync("192.0.2.1", ServingChange.Delay(5), null, It.IsAny<CancellationToken>()))
            .ReturnsAsync(new ClientChangeDto(NoErrors));

        var answer = await SetAsync(RecordKind.Clients, """{"delayMs": 5}""", "[\"192.0.2.1\", \"192.0.2.2\"]");

        Assert.AreEqual("192.0.2.1", (string)answer["changed"]![0]!["client"]!);
        Assert.AreEqual("192.0.2.2 never sent anything.", (string)answer["failed"]!["192.0.2.2"]!);
        _clients.Verify(
            x => x.SetAsync("192.0.2.2", It.IsAny<ServingChange>(), It.IsAny<bool?>(), It.IsAny<CancellationToken>()),
            Times.Never
        );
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
    public async Task GetAsync_Country_IsItsNameHoweverItIsAskedFor()
    {
        var country = new CountryDto("US", "United States");
        var time = DateTimeOffset.UnixEpoch;
        _clients
            .Setup(x => x.GetAsync("192.0.2.1", It.IsAny<CancellationToken>()))
            .ReturnsAsync(new ClientDto("192.0.2.1", country, null, null, null, null, false, null, false));
        _clients
            .Setup(x => x.GetPageAsync(It.IsAny<ClientsQuery>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(
                new ClientsPageDto(
                    new PagedDto<ClientActivity>([new ClientActivity { ClientIp = "192.0.2.1" }], 1, 0, 20),
                    new Dictionary<string, CountryDto> { ["192.0.2.1"] = country },
                    new Dictionary<string, int>(),
                    new Dictionary<string, int>(),
                    [],
                    time
                )
            );
        _requests
            .Setup(x => x.GetBreakdownAsync(It.IsAny<RequestsBreakdownQuery>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(
                (RequestsBreakdownQuery query, CancellationToken _) =>
                    new RequestsBreakdownDto(
                        query.By,
                        2,
                        query.By == BreakdownDimension.Country
                            ?
                            [
                                new RequestGroupDto("US", country, 1, 1, time, time),
                                new RequestGroupDto("unknown", null, 1, 1, time, time),
                            ]
                            : [new RequestGroupDto("192.0.2.1", country, 2, 1, time, time)],
                        time
                    )
            );

        var tools = Tools();
        var one = JsonNode.Parse(await tools.GetAsync("clients", JsonElement.Parse("\"192.0.2.1\"")))!;
        var byIds = JsonNode.Parse(
            await tools.GetAsync("clients", filter: JsonNode.Parse("""{"ids": ["192.0.2.1"]}""")!.AsObject())
        )!;
        var listed = JsonNode.Parse(await tools.GetAsync("clients"))!;
        var countries = JsonNode.Parse(await tools.GetAsync("requests", by: "country"))!["groups"]!;
        var clients = JsonNode.Parse(await tools.GetAsync("requests", by: "client"))!["groups"]!;

        Assert.AreEqual("United States", (string)one["country"]!);
        Assert.AreEqual("United States", Column(byIds, "country"));
        Assert.AreEqual("United States", Column(listed, "country"));
        Assert.AreEqual("United States, unknown", Column(countries, "country"));
        Assert.AreEqual("United States", Column(clients, "country"));
    }

    private static string Column(JsonNode table, string name)
    {
        var index = table["columns"]!.AsArray().Select(x => (string)x!).ToList().IndexOf(name);
        return string.Join(", ", table["rows"]!.AsArray().Select(x => (string?)x![index]));
    }

    [TestMethod]
    public async Task SetAsync_Report_IsSentOnlyWhenAskedOutright()
    {
        _clients
            .Setup(x => x.ReportAsync("192.0.2.1", "SOC", It.IsAny<CancellationToken>()))
            .ReturnsAsync(new ReportRequestDto(ReportOutcome.Queued, 4));

        await Assert.ThrowsExactlyAsync<McpException>(() =>
            SetAsync(RecordKind.Reports, """{"senderName": "SOC"}""", "[\"192.0.2.1\"]")
        );
        var sent = await SetAsync(RecordKind.Reports, """{"send": true, "senderName": "SOC"}""", "[\"192.0.2.1\"]");

        Assert.AreEqual((4, "Queued"), ((int)sent[0]!["reportId"]!, (string)sent[0]!["outcome"]!));
        _clients.Verify(x => x.ReportAsync("192.0.2.1", "SOC", It.IsAny<CancellationToken>()), Times.Once);
    }

    [TestMethod]
    public async Task SetAsync_Contacts_BlocksAndUnblocks()
    {
        _contacts
            .Setup(x => x.BlockAsync(It.IsAny<IReadOnlyCollection<string>>(), "bounces", It.IsAny<CancellationToken>()))
            .ReturnsAsync(new ContactsChangeDto(NoErrors, 1));
        _contacts
            .Setup(x => x.UnblockAsync(It.IsAny<IReadOnlyCollection<string>>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(new ContactsChangeDto(NoErrors, 1));

        await SetAsync(RecordKind.Contacts, """{"blocked": true, "note": "bounces"}""", "[\"abuse@a.example\"]");
        await SetAsync(RecordKind.Contacts, """{"blocked": false}""", "[\"@b.example\"]");

        _contacts.Verify(x => x.BlockAsync(new[] { "abuse@a.example" }, "bounces", It.IsAny<CancellationToken>()));
        _contacts.Verify(x => x.UnblockAsync(new[] { "@b.example" }, It.IsAny<CancellationToken>()));
    }

    [TestMethod]
    public void Create_Schemas_NameTheParametersAndTheirValues()
    {
        var tools = RecordTools.Create().ToDictionary(x => x.ProtocolTool.Name, x => x.ProtocolTool);

        foreach (
            var (name, method) in new[] { ("get", nameof(RecordTools.GetAsync)), ("set", nameof(RecordTools.SetAsync)) }
        )
            CollectionAssert.AreEquivalent(
                typeof(RecordTools)
                    .GetMethod(method)!
                    .GetParameters()
                    .Select(x => x.Name)
                    .Except(["cancellationToken"])
                    .ToArray(),
                tools[name].InputSchema.GetProperty("properties").EnumerateObject().Select(x => x.Name).ToArray()
            );
        CollectionAssert.AreEqual(Names<RecordKind>(), Values(tools["get"], "what"));
        CollectionAssert.AreEquivalent(Names<BreakdownDimension>(), Values(tools["get"], "by"));
        Assert.AreEqual(7, Values(tools["set"], "what").Length);
        foreach (var tool in tools.Values)
            Assert.AreEqual(
                "array",
                tool.InputSchema.GetProperty("properties")
                    .GetProperty("filter")
                    .GetProperty("properties")
                    .GetProperty("ids")
                    .GetProperty("type")
                    .GetString()
            );
        foreach (var outcome in Enum.GetNames<RequestOutcome>())
            Assert.Contains(outcome, tools["get"].Description!);
    }

    [TestMethod]
    public void EnsureKnown_FilterOutsideTheFilter_IsRefused()
    {
        var tool = RecordTools.Create()[0].ProtocolTool;

        RecordTools.EnsureKnown(tool, ["what", "limit"]);
        var exception = Assert.ThrowsExactly<McpException>(() => RecordTools.EnsureKnown(tool, ["what", "state"]));

        Assert.Contains("no argument state", exception.Message);
        exception = Assert.ThrowsExactly<McpException>(() =>
            RecordTools.EnsureKnown(RecordTools.Create()[1].ProtocolTool, ["what", "ids", "values"])
        );
        Assert.Contains("ids included, goes into filter", exception.Message);
    }

    [TestMethod]
    [DataRow(RecordKind.Entries, null, "host", null, 0)]
    [DataRow(RecordKind.Settings, """{"host": "a"}""", null, null, 0)]
    [DataRow(RecordKind.Reports, """{"state": "Sent"}""", null, null, 0)]
    [DataRow(RecordKind.Requests, null, "host", "path", 0)]
    [DataRow(RecordKind.Requests, null, "host", null, 2)]
    public async Task GetAsync_ArgumentThatWouldBeIgnored_IsRefused(
        RecordKind what,
        string? filter,
        string? by,
        string? sort,
        int page
    )
    {
        var exception = await Assert.ThrowsExactlyAsync<McpException>(() =>
            Tools().GetAsync(what.ToString(), filter: Json(filter), by: by, sort: sort, page: page)
        );

        Assert.Contains("cannot be used here", exception.Message);
    }

    [TestMethod]
    public async Task GetAsync_EntriesByIds_ShowsExpiredOnesAndNamesTheUnknown()
    {
        Known(
            new Entry
            {
                Id = 3,
                KeyHash = [1],
                Status = EntryStatus.Expired,
            }
        );
        Known(
            new Entry
            {
                Id = 9,
                KeyHash = [2],
                Status = EntryStatus.Ready,
            }
        );

        var found = await GetAsync(RecordKind.Entries, """{"ids": ["3", 9, "9", 77]}""", limit: 1);

        Assert.AreEqual((2, "Expired"), ((int)found["total"]!, (string)Cell(found, "state")!));
        Assert.HasCount(2, found["rows"]!.AsArray());
        Assert.AreEqual("""["77"]""", found["unknown"]!.ToJsonString());
        _entries.Verify(x => x.GetPageAsync(It.IsAny<EntriesQuery>(), It.IsAny<CancellationToken>()), Times.Never);
    }

    [TestMethod]
    public async Task GetAsync_ClientsByIds_DoesNotAskTheListOfRecentOnes()
    {
        _clients
            .Setup(x => x.GetAsync("192.0.2.1", It.IsAny<CancellationToken>()))
            .ReturnsAsync(new ClientDto("192.0.2.1", null, null, null, null, null, false, null, false));

        var found = await GetAsync(RecordKind.Clients, """{"ids": ["192.0.2.1", "192.0.2.2", "nobody"]}""");

        Assert.AreEqual("192.0.2.1", (string)Cell(found, "client")!);
        Assert.AreEqual("""["192.0.2.2","nobody"]""", found["unknown"]!.ToJsonString());
        _clients.Verify(x => x.GetPageAsync(It.IsAny<ClientsQuery>(), It.IsAny<CancellationToken>()), Times.Never);
    }

    [TestMethod]
    public async Task GetAsync_ContactById_IsFoundOnALaterPage()
    {
        _contacts
            .Setup(x => x.GetPageAsync(It.IsAny<BlockedContactsQuery>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(
                (BlockedContactsQuery x, CancellationToken _) =>
                    new BlockedContactsPageDto(
                        new PagedDto<BlockedContactDto>(
                            [
                                new BlockedContactDto(
                                    x.Page == 1 ? "@a.example" : "abuse@a.example",
                                    null,
                                    null,
                                    default
                                ),
                            ],
                            101,
                            x.Page,
                            100
                        ),
                        default
                    )
            );
        _reports
            .Setup(x => x.GetBouncedContactsAsync(It.IsAny<BouncedContactsQuery>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(new BouncedContactsPageDto(new PagedDto<BouncedContactDto>([], 0, 0, 100), default));

        var found = await GetAsync(RecordKind.Contacts, """{"ids": ["@A.example", "@b.example"]}""");

        Assert.AreEqual("@a.example", (string)Cell(found["blocked"]!, "contact")!);
        Assert.AreEqual("""["@b.example"]""", found["unknown"]!.ToJsonString());
    }

    [TestMethod]
    [DataRow(RecordKind.Entries, """{"ids": [1]}""", "host", null, 0)]
    [DataRow(RecordKind.Requests, """{"ids": [1]}""", null, "path", 0)]
    [DataRow(RecordKind.Requests, """{"ids": [1]}""", null, null, 1)]
    [DataRow(RecordKind.Clients, """{"ids": ["192.0.2.1"], "days": 7}""", null, null, 0)]
    [DataRow(RecordKind.Reports, """{"ids": ["192.0.2.1"]}""", null, null, 0)]
    [DataRow(RecordKind.Settings, """{"ids": [1]}""", null, null, 0)]
    [DataRow(RecordKind.Entries, """{"ids": ["x"]}""", null, null, 0)]
    public async Task GetAsync_IdsWithSomethingThatDoesNotFit_IsRefused(
        RecordKind what,
        string filter,
        string? by,
        string? sort,
        int page
    )
    {
        await Assert.ThrowsExactlyAsync<McpException>(() =>
            Tools().GetAsync(what.ToString(), filter: Json(filter), by: by, sort: sort, page: page)
        );
    }

    [TestMethod]
    [DataRow("2026-11-09T15:00:00+03:00", 12)]
    [DataRow("2026-11-09T12:00:00Z", 12)]
    [DataRow("2026-11-09T12:00:00", 12)]
    [DataRow("2026-11-09", 0)]
    public async Task GetAsync_Requests_TimesAreUtcUnlessTheySayOtherwise(string since, int hour)
    {
        RequestsQuery? asked = null;
        _requests
            .Setup(x => x.GetPageAsync(It.IsAny<RequestsQuery>(), It.IsAny<CancellationToken>()))
            .Callback<RequestsQuery, CancellationToken>((query, _) => asked = query)
            .ReturnsAsync(
                new RequestsPageDto(
                    new PagedDto<RequestRecord>([], 0, 0, 100),
                    new Dictionary<string, CountryDto>(),
                    new Dictionary<string, int>(),
                    new Dictionary<string, int>(),
                    [],
                    new Dictionary<long, RequestHoneytokenDto[]>(),
                    DateTimeOffset.UnixEpoch
                )
            );

        await GetAsync(RecordKind.Requests, $$"""{"since": "{{since}}"}""");

        Assert.AreEqual(new DateTimeOffset(2026, 11, 9, hour, 0, 0, TimeSpan.Zero), asked!.Filter.Since);
        Assert.AreEqual(TimeSpan.Zero, asked.Filter.Since!.Value.Offset);
    }

    [TestMethod]
    public async Task SetAsync_EmptyIds_ChangeNothing()
    {
        await Assert.ThrowsExactlyAsync<McpException>(() =>
            SetAsync(RecordKind.Entries, """{"state": "Expired"}""", "[]")
        );

        _entries.VerifyNoOtherCalls();
    }

    [TestMethod]
    public async Task SetAsync_SomeEntriesGone_NamesThem()
    {
        Known(
            new Entry
            {
                Id = 3,
                KeyHash = [1],
                Status = EntryStatus.Ready,
            }
        );
        _entries
            .Setup(x =>
                x.SetServingAsync(
                    It.IsAny<IReadOnlyCollection<long>>(),
                    ServingChange.Delay(5),
                    It.IsAny<CancellationToken>()
                )
            )
            .ReturnsAsync(new EntryChangeDto(NoErrors, [3]));
        _entries
            .Setup(x => x.ExpireAsync(It.IsAny<IReadOnlyCollection<long>>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(1);

        var delayed = await SetAsync(RecordKind.Entries, """{"delayMs": 5}""", "[3, 9]");
        var expired = await SetAsync(RecordKind.Entries, """{"state": "Expired"}""", "[3, 9]");

        Assert.AreEqual("[9]", delayed["skipped"]!.ToJsonString());
        Assert.AreEqual("""{"expired":1,"alreadyExpiredOrUnknown":1}""", expired.ToJsonString());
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
            .ReturnsAsync(
                new EntryDetailsDto(entry, null, false, null, null, 0, false, false, DateTimeOffset.UnixEpoch)
            );
    }

    private void Current(HoneyslopSettings settings, string? senderName = null)
    {
        _settings
            .Setup(x => x.GetAsync(It.IsAny<CancellationToken>()))
            .ReturnsAsync(new SettingsDto(settings, "default", 0, "x", null, null, senderName));
    }

    [TestMethod]
    public async Task SetAsync_Tokens_CreatesChangesAndDeletes()
    {
        var token = new HoneytokenDto(
            7,
            "s3cret-value",
            [HoneytokenFields.Body],
            "operator",
            DateTimeOffset.UnixEpoch,
            true,
            2,
            null
        );
        _honeytokens
            .Setup(x => x.CreateAsync("s3cret-value", null, It.IsAny<CancellationToken>()))
            .ReturnsAsync(new HoneytokenChangeDto(NoErrors, [7]));
        _honeytokens
            .Setup(x =>
                x.SetFieldsAsync(
                    new long[] { 7 },
                    new[] { HoneytokenFields.Body, HoneytokenFields.Cookies },
                    It.IsAny<CancellationToken>()
                )
            )
            .ReturnsAsync(new HoneytokenChangeDto(NoErrors, [7]));
        _honeytokens.Setup(x => x.DeleteAsync(new long[] { 7 }, It.IsAny<CancellationToken>())).ReturnsAsync(1);
        _honeytokens.Setup(x => x.GetAsync(7, It.IsAny<CancellationToken>())).ReturnsAsync(token);

        var created = await SetAsync(RecordKind.Tokens, """{"value": "s3cret-value"}""");
        var changed = await SetAsync(RecordKind.Tokens, """{"in": ["body", "cookies"]}""", "[7]");
        var deleted = await SetAsync(RecordKind.Tokens, """{"deleted": true}""", "[7]");

        Assert.AreEqual("s3cret-value", (string?)Cell(created, "value"));
        Assert.IsTrue((bool?)Cell(created, "searchingPast"));
        Assert.AreEqual("[\"Body\"]", Cell(changed, "in")!.ToJsonString());
        Assert.AreEqual(1, (int?)deleted["deleted"]);
    }

    [TestMethod]
    [DataRow("""{"in": ["Body"]}""", null)]
    [DataRow("""{"value": "another", "in": ["Body"]}""", "[7]")]
    [DataRow("""{"in": ["Body"], "deleted": true}""", "[7]")]
    [DataRow("""{"in": ["Everywhere"]}""", "[7]")]
    [DataRow("""{}""", "[7]")]
    public async Task SetAsync_TokensMalformed_SaysWhatThereIs(string values, string? ids)
    {
        var exception = await Assert.ThrowsExactlyAsync<McpException>(() => SetAsync(RecordKind.Tokens, values, ids));

        Assert.Contains(TokenRecords.Writable, exception.Message);
        _honeytokens.VerifyNoOtherCalls();
    }

    [TestMethod]
    public async Task SetAsync_RequestsDeleted_SaysHowMany()
    {
        _requests.Setup(x => x.DeleteAsync(new long[] { 3, 4 }, It.IsAny<CancellationToken>())).ReturnsAsync(2);

        var deleted = await SetAsync(RecordKind.Requests, """{"deleted": true}""", "[3, 4]");

        Assert.AreEqual(2, (int?)deleted["deleted"]);
    }

    [TestMethod]
    [DataRow("""{"deleted": true}""", null)]
    [DataRow("""{"deleted": true}""", "[]")]
    [DataRow("""{"deleted": false}""", "[3]")]
    [DataRow("""{"host": "x"}""", "[3]")]
    [DataRow("""{}""", "[3]")]
    public async Task SetAsync_RequestsMalformed_SaysWhatThereIs(string values, string? ids)
    {
        var exception = await Assert.ThrowsExactlyAsync<McpException>(() => SetAsync(RecordKind.Requests, values, ids));

        Assert.Contains(RequestRecords.Writable, exception.Message);
        _requests.VerifyNoOtherCalls();
    }

    [TestMethod]
    public async Task GetAsync_Request_ShowsWhatItsPageDoes()
    {
        var request = new RequestRecord
        {
            Id = 3,
            Method = "GET",
            Host = "a.example",
            Target = "/.env",
            Headers = "Accept: */*\nCookie: session=…",
            Outcome = RequestOutcome.Hit,
            ResponseStatus = 200,
            EntryId = 5,
        };
        _requests
            .Setup(x => x.GetAsync(3, It.IsAny<CancellationToken>()))
            .ReturnsAsync(
                new RequestDetailsDto(
                    request,
                    null,
                    false,
                    new SentResponse(200, [new ResponseHeader { Name = "Server", Value = "nginx" }], "KEY=1"),
                    "session=czNjcmV0LXZhbHVl"
                )
            );
        _honeytokens
            .Setup(x => x.GetFoundAsync(3, It.IsAny<CancellationToken>()))
            .ReturnsAsync([new HoneytokenMatchDto(Token(7, "s3cret-value"), [HoneytokenFields.Cookies])]);
        _texts
            .Setup(x => x.Note("session=czNjcmV0LXZhbHVl", HoneytokenFields.Cookies))
            .Returns(
                new TextNotesDto([Mark(7)], [new DecodedTextDto([TextEncodingKind.Base64], "s3cret-value", [Mark(7)])])
            );
        _texts.Setup(x => x.Note("KEY=1")).Returns(new TextNotesDto([Mark(8)], []));
        _texts
            .Setup(x => x.GetHoneytokensAsync(It.IsAny<CancellationToken>()))
            .ReturnsAsync([Token(7, "s3cret-value"), Token(8, "KEY=1")]);

        var shown = JsonNode.Parse(await Tools().GetAsync("requests", JsonDocument.Parse("3").RootElement))!;

        Assert.AreEqual("KEY=1", (string?)shown["response"]!["body"]);
        Assert.AreEqual("nginx", (string?)shown["response"]!["headers"]!["Server"]);
        Assert.AreEqual("Accept: */*\nCookie: session=czNjcmV0LXZhbHVl", (string?)shown["headers"]);
        Assert.AreEqual(
            """[{"in":"headers.Cookie","from":["Base64"],"text":"s3cret-value"}]""",
            shown["decoded"]!.ToJsonString()
        );
        Assert.AreEqual(
            """[{"id":7,"value":"s3cret-value","in":["Cookies"]},{"id":8,"value":"KEY=1","in":["response.body"]}]""",
            shown["tokens"]!.ToJsonString()
        );
    }

    [TestMethod]
    public async Task GetAsync_Entry_ShowsWhatItsPageDoes()
    {
        var entry = new Entry
        {
            Id = 5,
            Method = "GET",
            Host = "a.example",
            Target = "/",
            Status = EntryStatus.Ready,
            ResponseStatus = 200,
            ResponseHeaders = [new ResponseHeader { Name = "X-Key", Value = "s3cret%2Dvalue" }],
        };
        _entries
            .Setup(x => x.GetAsync(5, It.IsAny<CancellationToken>()))
            .ReturnsAsync(
                new EntryDetailsDto(
                    entry,
                    new CountryDto("NL", "Netherlands"),
                    true,
                    5,
                    null,
                    0,
                    false,
                    false,
                    DateTimeOffset.UnixEpoch
                )
            );
        _texts
            .Setup(x => x.Note("s3cret%2Dvalue"))
            .Returns(
                new TextNotesDto([Mark(7)], [new DecodedTextDto([TextEncodingKind.Url], "s3cret-value", [Mark(7)])])
            );
        _texts
            .Setup(x => x.GetHoneytokensAsync(It.IsAny<CancellationToken>()))
            .ReturnsAsync([Token(7, "s3cret-value")]);

        var shown = JsonNode.Parse(await Tools().GetAsync("entries", JsonDocument.Parse("5").RootElement))!;

        Assert.AreEqual("Netherlands", (string?)shown["country"]);
        Assert.AreEqual(
            """[{"in":"response.headers.X-Key","from":["Url"],"text":"s3cret-value"}]""",
            shown["decoded"]!.ToJsonString()
        );
        Assert.AreEqual(
            """[{"id":7,"value":"s3cret-value","in":["response.headers.X-Key"]}]""",
            shown["tokens"]!.ToJsonString()
        );
    }

    [TestMethod]
    public async Task GetAsync_Requests_TellWhereTheirTokensAre()
    {
        var request = new RequestRecord
        {
            Id = 3,
            ClientIp = "192.0.2.1",
            Method = "GET",
            Host = "a.example",
            Target = "/",
        };
        _requests
            .Setup(x => x.GetPageAsync(It.IsAny<RequestsQuery>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(
                new RequestsPageDto(
                    new PagedDto<RequestRecord>([request], 1, 0, 20),
                    new Dictionary<string, CountryDto> { ["192.0.2.1"] = new("NL", "Netherlands") },
                    new Dictionary<string, int>(),
                    new Dictionary<string, int>(),
                    ["192.0.2.1"],
                    new Dictionary<long, RequestHoneytokenDto[]>
                    {
                        [3] = [new RequestHoneytokenDto(7, "s3cret-value", [HoneytokenFields.Query])],
                    },
                    DateTimeOffset.UnixEpoch
                )
            );

        var listed = await GetAsync(RecordKind.Requests);

        Assert.AreEqual("""{"7":["Query"]}""", Cell(listed, "tokens")!.ToJsonString());
        Assert.AreEqual("Netherlands", (string?)Cell(listed, "country"));
        Assert.IsTrue((bool?)Cell(listed, "favorite"));
    }

    private static HoneytokenDto Token(long id, string value)
    {
        return new HoneytokenDto(id, value, [HoneytokenFields.Body], null, DateTimeOffset.UnixEpoch, false, 1, null);
    }

    private static TextMarkDto Mark(long honeytokenId)
    {
        return new TextMarkDto(0, 5, [new TextHitDto(honeytokenId, [], null)]);
    }

    private async Task<JsonNode> GetAsync(
        RecordKind what,
        string? filter = null,
        string? sort = null,
        int limit = RecordQuery.DefaultLimit,
        int page = 0
    )
    {
        return JsonNode.Parse(
            await Tools().GetAsync(what.ToString(), filter: Json(filter), sort: sort, limit: limit, page: page)
        )!;
    }

    private async Task<JsonNode> SetAsync(RecordKind what, string values, string? ids = null, string? filter = null)
    {
        return JsonNode.Parse(
            await Tools()
                .SetAsync(what.ToString(), Json(values)!, Json(ids is null ? filter : $$"""{"ids": {{ids}}}"""))
        )!;
    }

    private RecordTools Tools()
    {
        var views = new ViewBuilder(
            _entries.Object,
            _requests.Object,
            _clients.Object,
            _reports.Object,
            _contacts.Object,
            Mock.Of<IGeneratorsService>(),
            Mock.Of<IVersionsService>(),
            _honeytokens.Object,
            _settings.Object
        );
        return new RecordTools([
            new EntryRecords(_entries.Object, views),
            new ClientRecords(_clients.Object),
            new RequestRecords(_requests.Object, _honeytokens.Object, views),
            new TokenRecords(_honeytokens.Object),
            new ReportRecords(_reports.Object, _clients.Object),
            new ContactRecords(_contacts.Object, _reports.Object),
            new SettingRecords(_settings.Object),
        ]);
    }

    private static string[] Names<T>()
        where T : struct, Enum
    {
        return [.. Enum.GetValues<T>().Select(RecordJson.Name)];
    }

    private static string[] Values(Tool tool, string property)
    {
        return
        [
            .. tool
                .InputSchema.GetProperty("properties")
                .GetProperty(property)
                .GetProperty("enum")
                .EnumerateArray()
                .Select(x => x.GetString()!),
        ];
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
