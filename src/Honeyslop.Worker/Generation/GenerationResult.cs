using Honeyslop.Llm.Contracts;
using Honeyslop.Worker.Responses;

namespace Honeyslop.Worker.Generation;

// Completion: null when no model was asked.
public sealed record GenerationResult(GeneratedResponse Response, LlmCompletion? Completion);
