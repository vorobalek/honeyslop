using System.Text.Json;
using System.Text.RegularExpressions;
using Honeyslop.Common.Serializers;
using Honeyslop.Data.Contracts;
using Honeyslop.Data.Entities;
using Honeyslop.Data.Enums;
using Honeyslop.Data.Providers;
using Honeyslop.Data.Repositories;
using Honeyslop.Llm.Contracts;
using Honeyslop.Worker.Generation;
using Honeyslop.Worker.Generation.Internals;
using Honeyslop.Worker.Llm;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;
using Moq;

namespace Honeyslop.Worker.Tests.Generation;

[TestClass]
public sealed partial class GenerationWorkerTests
{
    private const long EntryId = 5;
    private static readonly DateTimeOffset Now = new(2026, 12, 31, 0, 0, 0, TimeSpan.Zero);

    [TestMethod]
    public async Task AutoHoneytokens_StoresTheOneTheModelWasGiven_BeforeTheResponse()
    {
        var setup = new Setup { Answer = x => $"<p>Build {x}</p>" };

        await setup.RunAsync();

        var honeytoken = setup.Honeytokens.Single();
        Assert.AreEqual($"<p>Build {honeytoken.Value}</p>", setup.Completed!.ResponseBody);
        Assert.IsTrue(honeytoken.Value.Length is >= 6 and <= 10);
        Assert.AreEqual(
            (HoneytokenFields.All, Honeytoken.CreatedAutomatically, (long?)null, (long?)null),
            (honeytoken.Fields, honeytoken.CreatedBy, honeytoken.SearchBelowId, honeytoken.SearchEntriesBelowId)
        );
        CollectionAssert.AreEqual(new[] { "honeytoken", "response" }, setup.Order);
    }

    [TestMethod]
    public async Task AutoHoneytokens_LeftOut_FailsTheAttemptForAnotherOne()
    {
        var setup = new Setup { Answer = _ => "<p>Welcome</p>" };

        await setup.RunAsync();

        StringAssert.StartsWith(setup.Error, Rejections.NoHoneytoken);
        Assert.IsNull(setup.Completed);
        Assert.IsEmpty(setup.Honeytokens);
    }

    [TestMethod]
    public async Task AutoHoneytokens_LeftOutOfTheLastAttempt_ServesTheResponseWithoutOne()
    {
        var setup = new Setup { Answer = _ => "<p>Welcome</p>", Attempts = 2 };

        await setup.RunAsync();

        Assert.AreEqual("<p>Welcome</p>", setup.Completed!.ResponseBody);
        Assert.IsEmpty(setup.Honeytokens);
    }

    [TestMethod]
    public async Task AutoHoneytokens_EntryTakenOver_DeletesTheHoneytoken()
    {
        var setup = new Setup { Answer = x => x!, Stored = false };

        await setup.RunAsync();

        Assert.HasCount(1, setup.Honeytokens);
        setup.Repository.Verify(
            x => x.DeleteAsync(It.Is<IReadOnlyCollection<long>>(y => y.Single() == 77), It.IsAny<CancellationToken>()),
            Times.Once
        );
    }

    [TestMethod]
    public async Task AutoHoneytokens_StoringTheResponseFails_DeletesTheHoneytoken()
    {
        var setup = new Setup { Answer = x => x!, StoreFailure = new InvalidOperationException("No database.") };

        await setup.RunAsync();

        Assert.AreEqual("No database.", setup.Error);
        setup.Repository.Verify(
            x => x.DeleteAsync(It.Is<IReadOnlyCollection<long>>(y => y.Single() == 77), It.IsAny<CancellationToken>()),
            Times.Once
        );
    }

    [TestMethod]
    public async Task AutoHoneytokensOff_AsksForNone()
    {
        var setup = new Setup { Answer = x => x ?? "<p>Welcome</p>", Enabled = false };

        await setup.RunAsync();

        Assert.AreEqual("<p>Welcome</p>", setup.Completed!.ResponseBody);
        Assert.IsEmpty(setup.Honeytokens);
    }

    [GeneratedRegex("must contain the string ([A-Za-z0-9]+),")]
    private static partial Regex AskedRegex();

    private sealed class Setup
    {
        private readonly TaskCompletionSource _finished = new(TaskCreationOptions.RunContinuationsAsynchronously);

        // Given the honeytoken of the prompt, null without one.
        public required Func<string?, string> Answer { get; init; }
        public bool Enabled { get; init; } = true;
        public int Attempts { get; init; }
        public bool Stored { get; init; } = true;
        public Exception? StoreFailure { get; init; }
        public Mock<IHoneytokenRepository> Repository { get; } = new();
        public List<Honeytoken> Honeytokens { get; } = [];
        public List<string> Order { get; } = [];
        public Entry? Completed { get; private set; }
        public string? Error { get; private set; }

        public async Task RunAsync()
        {
            var worker = Worker();
            await worker.StartAsync(CancellationToken.None);
            await _finished.Task.WaitAsync(TimeSpan.FromSeconds(10));
            // Lets what follows the response finish.
            await worker.StopAsync(CancellationToken.None);
        }

        private GenerationWorker Worker()
        {
            var entries = new Mock<IEntryRepository>();
            var claimed = 0;
            entries
                .Setup(x =>
                    x.TryClaimNextAsync(
                        "test",
                        It.IsAny<DateTimeOffset>(),
                        It.IsAny<DateTimeOffset>(),
                        It.IsAny<DateTimeOffset>(),
                        It.IsAny<DateTimeOffset>(),
                        It.IsAny<CancellationToken>()
                    )
                )
                .ReturnsAsync(() =>
                {
                    if (Interlocked.Increment(ref claimed) == 1)
                        return EntryId;
                    // Asked for more work, the worker is done with the first.
                    _finished.TrySetResult();
                    return null;
                });
            entries
                .Setup(x => x.GetByIdOrDefaultAsync(EntryId, It.IsAny<CancellationToken>()))
                .ReturnsAsync(
                    new Entry
                    {
                        Id = EntryId,
                        Status = EntryStatus.Pending,
                        Method = "GET",
                        Host = "a.test",
                        Target = "/",
                        Attempts = Attempts,
                    }
                );
            entries
                .Setup(x =>
                    x.CompleteAsync(
                        It.IsAny<Entry>(),
                        "test",
                        It.IsAny<DateTimeOffset>(),
                        It.IsAny<CancellationToken>()
                    )
                )
                .Callback<Entry, string, DateTimeOffset, CancellationToken>(
                    (entry, _, _, _) =>
                    {
                        Completed = entry;
                        Order.Add("response");
                    }
                )
                .Returns(() => StoreFailure is null ? Task.FromResult(Stored) : Task.FromException<bool>(StoreFailure));
            entries
                .Setup(x =>
                    x.FailAsync(
                        EntryId,
                        "test",
                        It.IsAny<string>(),
                        3,
                        It.IsAny<DateTimeOffset>(),
                        It.IsAny<CancellationToken>()
                    )
                )
                .Callback<long, string, string, int, DateTimeOffset, CancellationToken>(
                    (_, _, error, _, _, _) => Error = error
                )
                .Returns(Task.CompletedTask);
            Repository
                .Setup(x => x.TryAddAsync(It.IsAny<Honeytoken>(), It.IsAny<CancellationToken>()))
                .Callback<Honeytoken, CancellationToken>(
                    (honeytoken, _) =>
                    {
                        honeytoken.Id = 77;
                        Honeytokens.Add(honeytoken);
                        Order.Add("honeytoken");
                    }
                )
                .ReturnsAsync(true);
            var serverTime = new Mock<IServerTimeRepository>();
            serverTime.Setup(x => x.GetNowAsync(It.IsAny<CancellationToken>())).ReturnsAsync(Now);
            var settings = new Mock<ISettingsProvider>();
            settings
                .Setup(x => x.GetAsync(It.IsAny<CancellationToken>()))
                .ReturnsAsync(new HoneyslopSettings { AutoHoneytokensEnabled = Enabled });
            var dispatcher = new Mock<ILlmDispatcher>();
            dispatcher
                .Setup(x =>
                    x.CompleteAsync(
                        It.IsAny<LlmPrompt>(),
                        It.IsAny<TimeSpan>(),
                        It.IsAny<IProgress<LlmProgress>?>(),
                        It.IsAny<Func<string, CancellationToken, Task>?>(),
                        It.IsAny<CancellationToken>()
                    )
                )
                .ReturnsAsync(
                    (
                        LlmPrompt prompt,
                        TimeSpan _,
                        IProgress<LlmProgress>? _,
                        Func<string, CancellationToken, Task>? _,
                        CancellationToken _
                    ) =>
                    {
                        var asked = AskedRegex().Match(prompt.System);
                        var body = Answer(asked.Success ? asked.Groups[1].Value : null);
                        return new LlmCompletion(
                            JsonSerializer.Serialize(new { status = 200, body }),
                            "stop",
                            null,
                            null,
                            null
                        );
                    }
                );
            var options = new OptionsWrapper<WorkerOptions>(
                new WorkerOptions
                {
                    InstanceName = "test",
                    GenerationWorkers = 1,
                    MaxAttempts = 3,
                }
            );
            return new GenerationWorker(
                new GenerationSignal(options),
                settings.Object,
                new ServiceCollection()
                    .AddSingleton(entries.Object)
                    .AddSingleton(Repository.Object)
                    .AddSingleton(serverTime.Object)
                    .AddSingleton(dispatcher.Object)
                    .AddSingleton<IOptions<WorkerOptions>>(options)
                    .AddSingleton(TimeProvider.System)
                    .AddLogging()
                    .AddResponseGeneration()
                    .BuildServiceProvider()
                    .GetRequiredService<IServiceScopeFactory>(),
                Mock.Of<IJsonSerializer<GenerationOutputDto>>(),
                options,
                TimeProvider.System,
                NullLogger<GenerationWorker>.Instance
            );
        }
    }
}
