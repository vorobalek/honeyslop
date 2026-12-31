using Honeyslop.Common;
using Honeyslop.Data.Enums;
using Honeyslop.Data.Repositories;
using Microsoft.Extensions.DependencyInjection;
using Npgsql;

namespace Honeyslop.Data.Tests;

[TestClass]
[TestCategory("Integration")]
public sealed class ClientSettingsRepositoryTests : DatabaseTests
{
    private const string Ip = "203.0.113.7";

    [TestMethod]
    public async Task SetAsync_ChangesOnlyWhatIsGiven()
    {
        await SetAsync(new Optional<int?>(true, 1500), new Optional<NoiseTier?>(true, NoiseTier.Tier2), true);
        await SetAsync(new Optional<int?>(true, null), default, null);

        Assert.AreEqual(((int?)null, (NoiseTier?)NoiseTier.Tier2, true), await GetAsync());
    }

    [TestMethod]
    public async Task SetAsync_WhenOneOfThemFails_KeepsNone()
    {
        await using (var connection = new NpgsqlConnection(Database.ConnectionString))
        {
            await connection.OpenAsync();
            await using var command = new NpgsqlCommand(
                "alter table client_favorite add constraint nobody check (client_ip = '')",
                connection
            );
            await command.ExecuteNonQueryAsync();
        }

        await Assert.ThrowsExactlyAsync<PostgresException>(() =>
            SetAsync(new Optional<int?>(true, 1500), new Optional<NoiseTier?>(true, NoiseTier.Tier2), true)
        );

        Assert.AreEqual(((int?)null, (NoiseTier?)null, false), await GetAsync());
    }

    private async Task SetAsync(Optional<int?> delay, Optional<NoiseTier?> noise, bool? favorite)
    {
        await using var scope = Database.CreateScope();
        await scope
            .ServiceProvider.GetRequiredService<IClientSettingsRepository>()
            .SetAsync(Ip, delay, noise, favorite, "operator", DateTimeOffset.UtcNow, CancellationToken.None);
    }

    private async Task<(int? Delay, NoiseTier? Noise, bool Favorite)> GetAsync()
    {
        await using var scope = Database.CreateScope();
        var delay = await scope
            .ServiceProvider.GetRequiredService<IClientDelayRepository>()
            .GetOrDefaultAsync(Ip, CancellationToken.None);
        var noise = await scope
            .ServiceProvider.GetRequiredService<IClientNoiseRepository>()
            .GetOrDefaultAsync(Ip, CancellationToken.None);
        var favorites = await scope
            .ServiceProvider.GetRequiredService<IClientFavoriteRepository>()
            .GetAllAsync(CancellationToken.None);
        return (delay?.ResponseDelayMilliseconds, noise?.Tier, favorites.Contains(Ip));
    }
}
