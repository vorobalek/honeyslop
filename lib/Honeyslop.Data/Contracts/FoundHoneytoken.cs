using Honeyslop.Data.Enums;

namespace Honeyslop.Data.Contracts;

public sealed class FoundHoneytoken
{
    public required long RequestId { get; init; }
    public required long HoneytokenId { get; init; }
    public required string Value { get; init; }
    public required HoneytokenFields Found { get; init; }
}
