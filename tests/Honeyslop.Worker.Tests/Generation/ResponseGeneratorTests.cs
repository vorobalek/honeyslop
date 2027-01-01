using Honeyslop.Data.Contracts;
using Honeyslop.Data.Entities;
using Honeyslop.Llm.Contracts;
using Honeyslop.Llm.Exceptions;
using Honeyslop.Worker.Generation;
using Honeyslop.Worker.Generation.Internals;
using Honeyslop.Worker.Honeytokens;
using Honeyslop.Worker.Llm;
using Honeyslop.Worker.Profiling;
using Honeyslop.Worker.Responses;
using Microsoft.Extensions.Logging.Abstractions;
using Moq;

namespace Honeyslop.Worker.Tests.Generation;

[TestClass]
public sealed class ResponseGeneratorTests
{
    private static readonly GeneratedResponse Ready = new(200, [], "ready");
    private static readonly GeneratedResponse Processed = new(200, [], "processed", "k7Rw2mXq");
    private static readonly Bait Bait = new("k7Rw2mXq", true);

    private readonly Entry _entry = new() { Host = "shop.test", Target = "/" };
    private readonly HoneyslopSettings _settings = new();
    private readonly Mock<IRequestProfiler> _profiler = new();
    private readonly Mock<IResponder> _first = new();
    private readonly Mock<IResponder> _second = new();
    private readonly Mock<IHoneytokenIssuer> _issuer = new();
    private readonly Mock<IPromptBuilder> _prompts = new();
    private readonly Mock<ILlmDispatcher> _dispatcher = new();
    private readonly Mock<IResponsePipeline> _pipeline = new();
    private LlmCompletion _completion = new("""{"status":200,"body":"written"}""", "stop", null, null, null);

    public ResponseGeneratorTests()
    {
        _profiler.Setup(x => x.Profile(_entry)).Returns(new RequestProfile(ResponseKind.Site, "a page", "nginx"));
        _issuer.Setup(x => x.CreateAsync(_entry, _settings, It.IsAny<CancellationToken>())).ReturnsAsync(Bait);
        _dispatcher
            .Setup(x =>
                x.CompleteAsync(
                    It.IsAny<LlmPrompt>(),
                    It.IsAny<TimeSpan>(),
                    It.IsAny<IProgress<LlmProgress>?>(),
                    It.IsAny<Func<string, CancellationToken, Task>?>(),
                    It.IsAny<CancellationToken>()
                )
            )
            .ReturnsAsync(() => _completion);
        _pipeline.Setup(x => x.Process(It.IsAny<GeneratedResponse>(), It.IsAny<ResponseContext>())).Returns(Processed);
    }

    [TestMethod]
    public async Task Generate_ResponderAnswers_AsksNeitherTheNextOneNorTheModel()
    {
        _first.Setup(x => x.Respond(It.IsAny<ResponseContext>())).Returns(Ready);

        var result = await GenerateAsync();

        Assert.AreEqual(new GenerationResult(Ready, null), result);
        _second.VerifyNoOtherCalls();
        _issuer.VerifyNoOtherCalls();
        _dispatcher.VerifyNoOtherCalls();
    }

    [TestMethod]
    public async Task Generate_NoResponderAnswers_ProcessesWhatTheModelWroteWithTheHoneytoken()
    {
        var result = await GenerateAsync();

        Assert.AreEqual(new GenerationResult(Processed, _completion), result);
        _second.Verify(x => x.Respond(It.IsAny<ResponseContext>()), Times.Once);
        _prompts.Verify(x => x.Build(_entry, It.IsAny<AnswerPolicy>(), Bait.Value), Times.Once);
        _pipeline.Verify(
            x =>
                x.Process(
                    It.Is<GeneratedResponse>(y => y.Body == "written"),
                    It.Is<ResponseContext>(y => y.Entry == _entry && y.Bait == Bait)
                ),
            Times.Once
        );
    }

    [TestMethod]
    public async Task Generate_OwnerDescribedTheResponse_AsksNoResponder()
    {
        _entry.Guidance = "a blank page";
        _first.Setup(x => x.Respond(It.IsAny<ResponseContext>())).Returns(Ready);

        var result = await GenerateAsync();

        Assert.AreEqual(Processed, result.Response);
        _first.VerifyNoOtherCalls();
    }

    [TestMethod]
    public async Task Generate_CutOffByTheTokenLimit_IsTurnedDown()
    {
        _completion = _completion with { FinishReason = "length" };

        var exception = await Assert.ThrowsExactlyAsync<LlmException>(GenerateAsync);

        Assert.AreEqual(Rejections.CutOff, exception.Message);
        _pipeline.VerifyNoOtherCalls();
    }

    private Task<GenerationResult> GenerateAsync()
    {
        return new ResponseGenerator(
            _profiler.Object,
            [_first.Object, _second.Object],
            _issuer.Object,
            _prompts.Object,
            _dispatcher.Object,
            _pipeline.Object,
            NullLogger<ResponseGenerator>.Instance
        ).GenerateAsync(
            _entry,
            _settings,
            Mock.Of<IProgress<LlmProgress>>(),
            (_, _) => Task.CompletedTask,
            CancellationToken.None
        );
    }
}
