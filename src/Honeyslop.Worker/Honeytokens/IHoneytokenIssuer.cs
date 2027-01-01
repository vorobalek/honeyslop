using Honeyslop.Data.Contracts;
using Honeyslop.Data.Entities;

namespace Honeyslop.Worker.Honeytokens;

public interface IHoneytokenIssuer
{
    // Null when honeytokens are not made automatically.
    Task<Bait?> CreateAsync(Entry entry, HoneyslopSettings settings, CancellationToken cancellationToken);

    // Null when somebody else has the value by now.
    Task<Honeytoken?> StoreAsync(string value, DateTimeOffset now, CancellationToken cancellationToken);

    // Even when the worker is stopping.
    Task WithdrawAsync(Honeytoken honeytoken);
}
