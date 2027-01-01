using Honeyslop.Data.Contracts;
using Honeyslop.Data.Entities;
using Honeyslop.Data.Enums;
using Honeyslop.Data.Repositories;
using Microsoft.Extensions.Options;

namespace Honeyslop.Worker.Honeytokens.Internals;

internal sealed partial class HoneytokenIssuer(
    IHoneytokenRepository honeytokenRepository,
    IOptions<WorkerOptions> options,
    ILogger<HoneytokenIssuer> logger
) : IHoneytokenIssuer
{
    public async Task<Bait?> CreateAsync(Entry entry, HoneyslopSettings settings, CancellationToken cancellationToken)
    {
        if (!settings.AutoHoneytokensEnabled)
            return null;
        string value;
        do value = HoneytokenValue.Create(settings.AutoHoneytokenMinLength, settings.AutoHoneytokenMaxLength);
        while (await honeytokenRepository.GetByValueOrDefaultAsync(value, cancellationToken) is not null);
        // A response without a honeytoken is better than the 404 after the last attempt.
        return new Bait(value, entry.Attempts + 1 < options.Value.MaxAttempts);
    }

    public async Task<Honeytoken?> StoreAsync(string value, DateTimeOffset now, CancellationToken cancellationToken)
    {
        // Nobody has seen it yet, so there is no past to search.
        var honeytoken = new Honeytoken
        {
            Value = value,
            Fields = HoneytokenFields.All,
            CreatedBy = Honeytoken.CreatedAutomatically,
            CreatedAt = now,
        };
        return await honeytokenRepository.TryAddAsync(honeytoken, cancellationToken) ? honeytoken : null;
    }

    public async Task WithdrawAsync(Honeytoken honeytoken)
    {
        try
        {
            using var timeout = new CancellationTokenSource(TimeSpan.FromSeconds(5));
            await honeytokenRepository.DeleteAsync([honeytoken.Id], timeout.Token);
        }
        catch (Exception exception)
        {
            LogDeleteFailed(logger, exception, honeytoken.Id);
        }
    }

    [LoggerMessage(LogLevel.Warning, "Deleting honeytoken {honeytokenId}, which no response has, failed")]
    static partial void LogDeleteFailed(ILogger<HoneytokenIssuer> logger, Exception exception, long honeytokenId);
}
