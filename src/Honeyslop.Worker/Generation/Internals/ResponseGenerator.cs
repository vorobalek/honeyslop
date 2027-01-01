using Honeyslop.Data.Contracts;
using Honeyslop.Data.Entities;
using Honeyslop.Llm.Contracts;
using Honeyslop.Llm.Exceptions;
using Honeyslop.Worker.Honeytokens;
using Honeyslop.Worker.Llm;
using Honeyslop.Worker.Profiling;
using Honeyslop.Worker.Responses;

namespace Honeyslop.Worker.Generation.Internals;

internal sealed partial class ResponseGenerator(
    IRequestProfiler requestProfiler,
    IEnumerable<IResponder> responders,
    IHoneytokenIssuer honeytokenIssuer,
    IPromptBuilder promptBuilder,
    ILlmDispatcher llmDispatcher,
    IResponsePipeline responsePipeline,
    ILogger<ResponseGenerator> logger
) : IResponseGenerator
{
    public async Task<GenerationResult> GenerateAsync(
        Entry entry,
        HoneyslopSettings settings,
        IProgress<LlmProgress> progress,
        Func<string, CancellationToken, Task> dispatched,
        CancellationToken cancellationToken
    )
    {
        var policy = AnswerPolicy.For(entry, requestProfiler.Profile(entry), settings.AllowRefusals);
        var context = new ResponseContext(entry, policy);
        if (
            !policy.ByOwner
            && responders.Select(x => x.Respond(context)).FirstOrDefault(x => x is not null) is { } ready
        )
            return new GenerationResult(ready, null);

        var bait = await honeytokenIssuer.CreateAsync(entry, settings, cancellationToken);
        var completion = await llmDispatcher.CompleteAsync(
            promptBuilder.Build(entry, policy, bait?.Value),
            settings.GenerationTimeLimit,
            progress,
            dispatched,
            cancellationToken
        );
        if (completion.FinishReason == "length")
            throw new LlmException(Rejections.CutOff);

        var response = responsePipeline.Process(
            LlmResponseParser.Parse(completion.Content),
            context with
            {
                Bait = bait,
            }
        );
        if (bait is not null && response is { Honeytoken: null, Status: not StatusCodes.Status404NotFound })
            LogNoHoneytoken(logger, entry.Id, entry.Method, entry.Host, entry.Target);
        return new GenerationResult(response, completion);
    }

    [LoggerMessage(
        LogLevel.Warning,
        "Entry {entryId} {method} {host}{target} is served without a honeytoken: the model left it out"
    )]
    static partial void LogNoHoneytoken(
        ILogger<ResponseGenerator> logger,
        long entryId,
        string? method,
        string? host,
        string? target
    );
}
