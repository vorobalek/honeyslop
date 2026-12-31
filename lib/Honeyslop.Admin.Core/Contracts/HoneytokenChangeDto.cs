namespace Honeyslop.Admin.Core.Contracts;

public sealed record HoneytokenChangeDto(IReadOnlyDictionary<string, string> Errors,
    long[] Ids)
{
    public bool Done => Errors.Count == 0;
}
