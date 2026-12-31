namespace Honeyslop.Admin.Core.Contracts;

public sealed record ClientChangeDto(IReadOnlyDictionary<string, string> Errors)
{
    public bool Changed => Errors.Count == 0;
}
