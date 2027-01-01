using Honeyslop.Data.Entities;

namespace Honeyslop.Worker.Responses;

// Honeytoken: the one made for this generation, if the response has it.
public sealed record GeneratedResponse(
    int Status,
    IReadOnlyList<ResponseHeader> Headers,
    string Body,
    string? Honeytoken = null
);
