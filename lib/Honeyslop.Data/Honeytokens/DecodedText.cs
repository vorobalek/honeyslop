namespace Honeyslop.Data.Honeytokens;

public sealed class DecodedText
{
    private readonly TextReading _reading;

    internal DecodedText(TextReading reading)
    {
        _reading = reading;
    }

    public TextEncodingKind[] Encodings => _reading.Encodings;
    public string Text => _reading.Text;

    // The same match in the text this one is decoded from.
    public TextMatch InSource(TextMatch match)
    {
        var (from, to) = _reading.Locate(match.From, match.To - match.From);
        return match with
        {
            From = from,
            To = to
        };
    }
}
