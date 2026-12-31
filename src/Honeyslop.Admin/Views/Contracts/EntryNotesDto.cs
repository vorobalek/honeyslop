using Honeyslop.Admin.Core.Contracts;

namespace Honeyslop.Admin.Views.Contracts;

public sealed record EntryNotesDto(
    TextNotesDto Host,
    TextNotesDto Target,
    TextNotesDto RequestHeaders,
    TextNotesDto RequestBody,
    ResponseNotesDto Response
);
