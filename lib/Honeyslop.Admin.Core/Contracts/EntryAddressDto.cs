namespace Honeyslop.Admin.Core.Contracts;

public sealed record EntryAddressDto(string Method,
    string Host,
    string Target);