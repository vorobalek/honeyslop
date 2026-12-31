using Honeyslop.Data.Honeytokens;

namespace Honeyslop.Admin.Core.Contracts;

public sealed record DecodedTextDto(TextEncodingKind[] Encodings, string Text, TextMarkDto[] Marks);
