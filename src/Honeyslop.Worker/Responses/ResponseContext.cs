using Honeyslop.Data.Entities;
using Honeyslop.Worker.Honeytokens;
using Honeyslop.Worker.Llm;

namespace Honeyslop.Worker.Responses;

// Bait: null when the response needs no honeytoken.
public sealed record ResponseContext(Entry Entry, AnswerPolicy Policy, Bait? Bait = null)
{
    public string Host => Entry.Host ?? string.Empty;

    public string Target => Entry.Target ?? string.Empty;
}
