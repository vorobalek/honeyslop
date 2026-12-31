using Honeyslop.Admin.Core.Contracts;

namespace Honeyslop.Admin.Views.Contracts;

// Hidden: the values of the cookies are left out.
public sealed record RequestHeaderDto(string Name, string Value, bool Hidden, TextNotesDto Notes);
