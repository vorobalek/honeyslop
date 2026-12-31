using Honeyslop.Data.Entities;

namespace Honeyslop.Data.Honeytokens;

// Whether an entry has a honeytoken, in the request it was made for or in its response.
public sealed class EntryText(Entry entry)
{
    private readonly ReadableText[] _parts =
    [
        new(entry.Host),
        new(entry.Target),
        new(entry.RequestHeaders),
        new(entry.RequestBody),
        .. entry.ResponseHeaders.Select(x => new ReadableText(x.Value)),
        new(entry.ResponseBody),
    ];

    public bool Has(string value)
    {
        return _parts.Any(x => x.Has(value));
    }
}
