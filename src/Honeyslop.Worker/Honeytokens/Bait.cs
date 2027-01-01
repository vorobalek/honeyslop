namespace Honeyslop.Worker.Honeytokens;

// A new honeytoken for one generation. Required: a response without it is turned down.
public sealed record Bait(string Value, bool Required);
