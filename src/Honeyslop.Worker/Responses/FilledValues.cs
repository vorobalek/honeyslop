namespace Honeyslop.Worker.Responses;

// What was put in place of the placeholders of one response: a value repeated there stays the same everywhere, and one the client
// sent or the owner asked for is kept. So is one with the honeytoken in it.
public sealed class FilledValues(string sent, string? honeytoken)
{
    private readonly Dictionary<string, string> _filled = new(StringComparer.Ordinal);
    private readonly List<string> _secrets = [];

    // Those that may be any letters and digits.
    public IReadOnlyList<string> Secrets => _secrets;

    public bool IsSent(string value)
    {
        return sent.Contains(value, StringComparison.Ordinal);
    }

    public string Once(string value, Func<string, string> fill)
    {
        return IsSent(value) || honeytoken is not null && value.Contains(honeytoken, StringComparison.Ordinal)
            ? value
            : Filled(value, fill);
    }

    public string Filled(string value, Func<string, string> fill)
    {
        if (!_filled.TryGetValue(value, out var filled))
            _filled[value] = filled = fill(value);
        return filled;
    }

    public string Secret(string value)
    {
        _secrets.Add(value);
        return value;
    }
}
