namespace Honeyslop.Data.Enums;

// The parts of a request where a honeytoken is looked for.
[Flags]
public enum HoneytokenFields
{
    None = 0,
    Host = 1,
    Path = 2,
    Query = 4,
    Headers = 8,
    Cookies = 16,
    Body = 32,
    All = Host | Path | Query | Headers | Cookies | Body,
}
