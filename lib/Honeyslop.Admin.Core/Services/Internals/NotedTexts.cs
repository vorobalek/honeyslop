using Honeyslop.Admin.Core.Contracts;
using Honeyslop.Data.Entities;
using Honeyslop.Data.Enums;
using Honeyslop.Data.Honeytokens;

namespace Honeyslop.Admin.Core.Services.Internals;

internal sealed class NotedTexts(
    Honeytoken[] ofRequest,
    Honeytoken[] ofEntry,
    Func<IReadOnlyCollection<long>, CancellationToken, Task<HoneytokenDto[]>> load
) : INotedTexts
{
    private readonly HashSet<long> _noted = [];

    public TextNotesDto Note(string? text)
    {
        return Note(new ReadableText(text), ofEntry, _ => HoneytokenFields.All);
    }

    public TextNotesDto Note(string? text, HoneytokenFields field)
    {
        return Note(
            new ReadableText(text),
            ofRequest,
            _ => field,
            field == HoneytokenFields.Host ? StringComparison.OrdinalIgnoreCase : StringComparison.Ordinal
        );
    }

    public TextNotesDto NoteTarget(string target)
    {
        return Note(new ReadableText(target), ofRequest, x => RequestText.FieldOf(target, x));
    }

    public Task<HoneytokenDto[]> GetHoneytokensAsync(CancellationToken cancellationToken)
    {
        return load(_noted, cancellationToken);
    }

    private TextNotesDto Note(
        ReadableText text,
        Honeytoken[] honeytokens,
        Func<TextMatch, HoneytokenFields> fieldOf,
        StringComparison comparison = StringComparison.Ordinal
    )
    {
        return new TextNotesDto(
            Mark(text, honeytokens, fieldOf, comparison),
            [
                .. text.Decoded.Select(x => new DecodedTextDto(
                    x.Encodings,
                    x.Text,
                    Mark(new ReadableText(x.Text), honeytokens, y => fieldOf(x.InSource(y)), comparison)
                )),
            ]
        );
    }

    private TextMarkDto[] Mark(
        ReadableText text,
        Honeytoken[] honeytokens,
        Func<TextMatch, HoneytokenFields> fieldOf,
        StringComparison comparison
    )
    {
        var marks = new List<TextMarkDto>();
        var found = honeytokens
            .SelectMany(x =>
                text.Find(x.Value, comparison)
                    .Where(y => (x.Fields & fieldOf(y)) != 0)
                    .Select(y => (Honeytoken: x, Match: y))
            )
            .GroupBy(x => (x.Match.From, x.Match.To))
            .OrderBy(x => x.Key.From)
            .ThenByDescending(x => x.Key.To);
        foreach (var group in found)
        {
            if (marks.Count > 0 && group.Key.From < marks[^1].To)
                continue;
            marks.Add(
                new TextMarkDto(
                    group.Key.From,
                    group.Key.To,
                    [.. group.Select(x => new TextHitDto(x.Honeytoken.Id, x.Match.Encodings, x.Match.Decoded))]
                )
            );
            _noted.UnionWith(group.Select(x => x.Honeytoken.Id));
        }

        return [.. marks];
    }
}
