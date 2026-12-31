namespace Honeyslop.Data.Honeytokens;

// Where in a text a value is. Encodings: what it is wrapped in, the outermost first. Decoded: what is around it once unwrapped.
public sealed record TextMatch(int From, int To, TextEncodingKind[] Encodings, string? Decoded);
