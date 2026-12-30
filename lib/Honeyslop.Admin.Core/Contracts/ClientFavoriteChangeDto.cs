namespace Honeyslop.Admin.Core.Contracts;

public sealed record ClientFavoriteChangeDto(IReadOnlyDictionary<string, string> Errors,
    bool Favorite)
{
    public bool Changed => Errors.Count == 0;
}