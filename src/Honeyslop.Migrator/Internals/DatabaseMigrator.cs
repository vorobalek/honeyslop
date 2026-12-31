using Honeyslop.Common;
using Honeyslop.Data;
using Honeyslop.Data.Enums;
using Honeyslop.Data.Repositories;
using Honeyslop.Migrator.Configuration;
using Microsoft.EntityFrameworkCore;

namespace Honeyslop.Migrator.Internals;

internal sealed partial class DatabaseMigrator(
    ApplicationDbContext dbContext,
    IComponentInstanceRepository instanceRepository,
    IGlobalCancellationTokenSource globalCancellationTokenSource,
    ILogger<DatabaseMigrator> logger
) : IMigrator
{
    public async Task MigrateAsync()
    {
        var cancellationToken = globalCancellationTokenSource.Token;
        if (!dbContext.Database.IsRelational())
            return;

        var pending = (await dbContext.Database.GetPendingMigrationsAsync(cancellationToken)).ToArray();
        LogApplying(logger, pending.Length, string.Join(", ", pending));
        // A migration may rewrite a table of any size.
        dbContext.Database.SetCommandTimeout(TimeSpan.FromHours(1));
        await dbContext.Database.MigrateAsync(cancellationToken);
        LogUpToDate(logger);
        await instanceRepository.ReportAsync(
            ComponentKind.Migrator,
            AppConfiguration.InstanceName,
            BuildInfo.Commit,
            DateTimeOffset.UtcNow,
            cancellationToken
        );
        await instanceRepository.DeleteOthersAsync(
            ComponentKind.Migrator,
            AppConfiguration.InstanceName,
            cancellationToken
        );
    }

    [LoggerMessage(LogLevel.Information, "Applying {count} pending migrations: {migrations}")]
    static partial void LogApplying(ILogger<DatabaseMigrator> logger, int count, string migrations);

    [LoggerMessage(LogLevel.Information, "Database is up to date")]
    static partial void LogUpToDate(ILogger<DatabaseMigrator> logger);
}
