using System.Text.Json.Serialization;
using Honeyslop.Admin.Core.Contracts;
using Honeyslop.Data.Entities;

namespace Honeyslop.Admin.Views.Contracts;

// Headers: a note for each, in their order.
public sealed record ResponseNotesDto(TextNotesDto[] Headers, TextNotesDto Body)
{
    [JsonIgnore]
    public bool HasHoneytoken =>
        Headers.Append(Body).Any(x => x.Marks.Length > 0 || x.Decoded.Any(y => y.Marks.Length > 0));

    public static ResponseNotesDto Of(IEnumerable<ResponseHeader> headers, string? body, INotedTexts texts)
    {
        return new ResponseNotesDto([.. headers.Select(x => texts.Note(x.Value))], texts.Note(body));
    }
}
