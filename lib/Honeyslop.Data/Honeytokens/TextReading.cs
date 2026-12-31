using System.Buffers;
using System.Globalization;
using System.Text;

namespace Honeyslop.Data.Honeytokens;

// A text decoded one way, knowing where in the source each of its characters comes from.
internal sealed class TextReading
{
    private readonly List<int> _from = [];
    private readonly List<int> _to = [];
    private readonly StringBuilder _text = new();
    private string? _complete;

    private TextReading(TextEncodingKind[] encodings, bool isFragment, bool isGuess = false)
    {
        Encodings = encodings;
        IsFragment = isFragment;
        IsGuess = isGuess;
    }

    public TextEncodingKind[] Encodings { get; }

    // Decoded out of a part of the source that means nothing to the eye.
    public bool IsFragment { get; }

    // A plus may be a space or a plus.
    public bool IsGuess { get; }

    public string Text => _complete ??= _text.ToString();

    public static TextReading Of(string source)
    {
        var reading = new TextReading([], false);
        for (var index = 0; index < source.Length; index++)
            reading.Append(source[index], index, index + 1);
        return reading;
    }

    public (int From, int To) Locate(int index, int length)
    {
        return (_from[index], _to[index + length - 1]);
    }

    public TextReading Decode(string decoded, int index, int length, TextEncodingKind encoding)
    {
        var (from, to) = Locate(index, length);
        var reading = new TextReading([.. Encodings, encoding], true, IsGuess);
        foreach (var symbol in decoded)
            reading.Append(symbol, from, to);
        return reading;
    }

    public TextReading? DecodeUrl(bool plusIsSpace)
    {
        if (!Text.Contains('%') && !(plusIsSpace && Text.Contains('+')))
            return null;
        var reading = new TextReading([.. Encodings, TextEncodingKind.Url], IsFragment, IsGuess || plusIsSpace);
        var bytes = new List<byte>();
        for (var index = 0; index < Text.Length; )
        {
            bytes.Clear();
            while (
                index + bytes.Count * 3 + 2 < Text.Length
                && Text[index + bytes.Count * 3] == '%'
                && byte.TryParse(
                    Text.AsSpan(index + bytes.Count * 3 + 1, 2),
                    NumberStyles.AllowHexSpecifier,
                    CultureInfo.InvariantCulture,
                    out var escaped
                )
            )
                bytes.Add(escaped);
            if (bytes.Count == 0)
            {
                reading.Copy(this, plusIsSpace && Text[index] == '+' ? ' ' : Text[index], index, 1);
                index++;
                continue;
            }

            var escapes = bytes.ToArray().AsSpan();
            while (escapes.Length > 0)
            {
                var isValid = Rune.DecodeFromUtf8(escapes, out var rune, out var consumed) == OperationStatus.Done;
                if (isValid)
                    foreach (var symbol in rune.ToString())
                        reading.Copy(this, symbol, index, consumed * 3);
                else
                    for (var offset = 0; offset < consumed * 3; offset++)
                        reading.Copy(this, Text[index + offset], index + offset, 1);
                index += consumed * 3;
                escapes = escapes[consumed..];
            }
        }

        return reading;
    }

    public TextReading? DecodeJson()
    {
        if (!Text.Contains('\\'))
            return null;
        var reading = new TextReading([.. Encodings, TextEncodingKind.Json], IsFragment, IsGuess);
        for (var index = 0; index < Text.Length; )
        {
            var (symbol, length) = (Text[index], 1);
            if (symbol == '\\' && index + 1 < Text.Length)
                (symbol, length) = Text[index + 1] switch
                {
                    'u'
                        when index + 5 < Text.Length
                            && ushort.TryParse(
                                Text.AsSpan(index + 2, 4),
                                NumberStyles.AllowHexSpecifier,
                                CultureInfo.InvariantCulture,
                                out var code
                            ) => ((char)code, 6),
                    'n' => ('\n', 2),
                    'r' => ('\r', 2),
                    't' => ('\t', 2),
                    var escaped => (escaped, 2),
                };
            reading.Copy(this, symbol, index, length);
            index += length;
        }

        return reading;
    }

    private void Copy(TextReading source, char symbol, int index, int length)
    {
        var (from, to) = source.Locate(index, length);
        Append(symbol, from, to);
    }

    private void Append(char symbol, int from, int to)
    {
        // Values have line feeds only.
        if (symbol == '\n' && _text.Length > 0 && _text[^1] == '\r')
        {
            _text[^1] = symbol;
            _to[^1] = to;
            return;
        }

        _text.Append(symbol);
        _from.Add(from);
        _to.Add(to);
    }
}
