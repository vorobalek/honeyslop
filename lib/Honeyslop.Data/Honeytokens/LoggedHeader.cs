namespace Honeyslop.Data.Honeytokens;

public sealed record LoggedHeader(string Name, string Value)
{
    private const string Separator = ": ";

    public bool IsCookie => Name.Equals("Cookie", StringComparison.OrdinalIgnoreCase);

    public static LoggedHeader[] Parse(string? headers)
    {
        return
        [
            .. (headers ?? string.Empty)
                .Split('\n', StringSplitOptions.RemoveEmptyEntries)
                .Select(x =>
                    x.Split(Separator, 2) is [var name, var value]
                        ? new LoggedHeader(name, value)
                        : new LoggedHeader(string.Empty, x)
                ),
        ];
    }

    public override string ToString()
    {
        return Name.Length > 0 ? Name + Separator + Value : Value;
    }
}
