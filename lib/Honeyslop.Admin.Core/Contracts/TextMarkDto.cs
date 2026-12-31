namespace Honeyslop.Admin.Core.Contracts;

// A part of a text that has honeytokens: more than one when they are encoded together.
public sealed record TextMarkDto(int From, int To, TextHitDto[] Hits);
