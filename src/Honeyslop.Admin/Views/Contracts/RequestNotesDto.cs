using Honeyslop.Admin.Core.Contracts;

namespace Honeyslop.Admin.Views.Contracts;

public sealed record RequestNotesDto(
    TextNotesDto Host,
    TextNotesDto Target,
    TextNotesDto Body,
    ResponseNotesDto Response
);
