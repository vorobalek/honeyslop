using Honeyslop.Admin.Core.Contracts;
using Honeyslop.Data.Entities;

namespace Honeyslop.Admin.Views.Contracts;

// Headers: a note for each, in their order.
public sealed record ResponseNotesDto(TextNotesDto[] Headers, TextNotesDto Body)
{
    public static ResponseNotesDto Of(IEnumerable<ResponseHeader> headers, string? body, INotedTexts texts)
    {
        return new ResponseNotesDto([.. headers.Select(x => texts.Note(x.Value))], texts.Note(body));
    }
}
