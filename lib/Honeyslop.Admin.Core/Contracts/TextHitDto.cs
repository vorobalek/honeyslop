using Honeyslop.Data.Honeytokens;

namespace Honeyslop.Admin.Core.Contracts;

// Encodings: what the honeytoken is wrapped in, the outermost first. Decoded: what is around it once unwrapped.
public sealed record TextHitDto(long HoneytokenId, TextEncodingKind[] Encodings, string? Decoded);
