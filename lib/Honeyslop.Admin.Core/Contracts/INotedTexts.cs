using Honeyslop.Data.Enums;

namespace Honeyslop.Admin.Core.Contracts;

// Points out honeytokens in texts and remembers which ones there were.
public interface INotedTexts
{
    // Those in a response or in an entry, wherever they are looked for.
    TextNotesDto Note(string? text);

    // Those looked for in the field.
    TextNotesDto Note(string? text, HoneytokenFields field);
    TextNotesDto NoteTarget(string target);
    Task<HoneytokenDto[]> GetHoneytokensAsync(CancellationToken cancellationToken);
}
