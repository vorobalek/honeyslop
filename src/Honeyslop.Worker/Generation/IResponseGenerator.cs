using Honeyslop.Data.Contracts;
using Honeyslop.Data.Entities;
using Honeyslop.Llm.Contracts;

namespace Honeyslop.Worker.Generation;

public interface IResponseGenerator
{
    // Dispatched: called with the name of the generator that takes the request.
    Task<GenerationResult> GenerateAsync(
        Entry entry,
        HoneyslopSettings settings,
        IProgress<LlmProgress> progress,
        Func<string, CancellationToken, Task> dispatched,
        CancellationToken cancellationToken
    );
}
