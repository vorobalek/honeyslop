using Honeyslop.Data.Enums;

namespace Honeyslop.Admin.Core.Contracts;

public sealed record HoneytokenMatchDto(HoneytokenDto Honeytoken,
    HoneytokenFields[] Found);
