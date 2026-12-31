using Honeyslop.Data.Entities;
using Honeyslop.Data.Honeytokens;

namespace Honeyslop.Trap.Requests;

public sealed record RequestLogItem(RequestRecord Record,
    RequestText Text,
    bool IsUpdate);
