using Honeyslop.Data.Enums;

namespace Honeyslop.Admin.Core.Contracts;

public sealed record RequestHoneytokenDto(long Id, string Value, HoneytokenFields[] Found);
