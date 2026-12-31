using Honeyslop.Admin.Core.Contracts;
using Honeyslop.Admin.Views.Contracts;
using Honeyslop.Data.Entities;
using Honeyslop.Data.Honeytokens;

namespace Honeyslop.Admin.Mcp.Records;

// What the pages point out in the texts of a record: the honeytokens there, and what is encoded decoded.
internal sealed class RecordNotes
{
    private readonly List<(string Place, TextNotesDto Notes)> _notes = [];

    public RecordNotes Add(string place, TextNotesDto notes)
    {
        _notes.Add((place, notes));
        return this;
    }

    public RecordNotes Add(IReadOnlyCollection<ResponseHeader> headers, ResponseNotesDto response)
    {
        foreach (var (header, notes) in headers.Zip(response.Headers))
            Add($"response.headers.{header.Name}", notes);
        return Add("response.body", response.Body);
    }

    public DecodedRow[]? Decoded()
    {
        return NullIfEmpty(
            _notes.SelectMany(x => x.Notes.Decoded.Select(y => new DecodedRow(x.Place, y.Encodings, y.Text)))
        );
    }

    // Elsewhere: where they are besides the places pointed out here.
    public TokenRow[]? Tokens(HoneytokenDto[] noted, IReadOnlyCollection<HoneytokenMatchDto> elsewhere)
    {
        var places = _notes
            .SelectMany(x => x.Notes.Marks.SelectMany(y => y.Hits).Select(y => (y.HoneytokenId, x.Place)))
            .Distinct()
            .ToLookup(x => x.HoneytokenId, x => x.Place);
        return NullIfEmpty(
            noted
                .Concat(elsewhere.Select(x => x.Honeytoken))
                .DistinctBy(x => x.Id)
                .OrderBy(x => x.Id)
                .Select(x => new TokenRow(
                    x.Id,
                    x.Value,
                    [
                        .. elsewhere
                            .Where(y => y.Honeytoken.Id == x.Id)
                            .SelectMany(y => y.Found)
                            .Select(y => y.ToString()),
                        .. places[x.Id],
                    ]
                ))
        );
    }

    private static T[]? NullIfEmpty<T>(IEnumerable<T> rows)
    {
        T[] all = [.. rows];
        return all.Length > 0 ? all : null;
    }

    internal sealed record DecodedRow(string In, TextEncodingKind[] From, string Text);

    internal sealed record TokenRow(long Id, string Value, string[] In);
}
