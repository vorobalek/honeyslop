using System.Diagnostics.CodeAnalysis;
using Honeyslop.Data.Entities;
using Honeyslop.Data.Honeytokens;

namespace Honeyslop.Trap.Requests;

public interface IRequestLog
{
    void Add(RequestRecord record, RequestText text);
    void Update(RequestRecord record, RequestText text);
    IAsyncEnumerable<RequestLogItem> ReadAllAsync(CancellationToken cancellationToken);
    bool TryRead([MaybeNullWhen(false)] out RequestLogItem item);
}
