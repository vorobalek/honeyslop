using Honeyslop.Data.Enums;
using Honeyslop.Data.Presence;
using Honeyslop.Data.Providers;
using Honeyslop.Data.Providers.Internals;
using Honeyslop.Data.Repositories;
using Honeyslop.Data.Repositories.Internals;
using Microsoft.AspNetCore.Hosting;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;

namespace Honeyslop.Data;

public static class WebHostBuilderExtensions
{
    extension(IWebHostBuilder builder)
    {
        public IWebHostBuilder AddDatabase(string? connectionString = null)
        {
            return builder.ConfigureServices((context, services) =>
            {
                services
                    .AddScoped<IEntryRepository, EntryRepository>()
                    .AddScoped<ISettingsRepository, SettingsRepository>()
                    .AddScoped<IRequestRepository, RequestRepository>()
                    .AddScoped<IClientWhoisRepository, ClientWhoisRepository>()
                    .AddScoped<IAbuseReportRepository, AbuseReportRepository>()
                    .AddScoped<IBlockedAbuseContactRepository, BlockedAbuseContactRepository>()
                    .AddScoped<IAbuseReportBounceRepository, AbuseReportBounceRepository>()
                    .AddScoped<IMailboxCursorRepository, MailboxCursorRepository>()
                    .AddScoped<IClientDelayRepository, ClientDelayRepository>()
                    .AddScoped<IClientNoiseRepository, ClientNoiseRepository>()
                    .AddScoped<IClientFavoriteRepository, ClientFavoriteRepository>()
                    .AddScoped<IClientProbeRepository, ClientProbeRepository>()
                    .AddScoped<IDelayLearningJobRepository, DelayLearningJobRepository>()
                    .AddScoped<IComponentInstanceRepository, ComponentInstanceRepository>()
                    .AddScoped<IServerTimeRepository, ServerTimeRepository>()
                    .AddScoped<IDataProtectionKeyRepository, DataProtectionKeyRepository>()
                    .AddDbContext<ApplicationDbContext>(optionsBuilder => optionsBuilder
                        .UseNpgsql(
                            connectionString ?? context.Configuration.GetConnectionString("Default"),
                            options => options.MigrationsAssembly("Honeyslop.Migrator")));
            });
        }

        public IWebHostBuilder AddPresence(string instanceName, Func<IServiceProvider, IReadOnlyDictionary<ComponentKind, string?>> commits)
        {
            return builder.ConfigureServices(services =>
            {
                services
                    .AddHostedService<PresenceService>()
                    .AddOptions<PresenceOptions>()
                    .Configure<IServiceProvider>((options, serviceProvider) =>
                    {
                        options.InstanceName = instanceName;
                        options.Commits = commits(serviceProvider);
                    });
            });
        }

        public IWebHostBuilder AddSettingsCache()
        {
            return builder.ConfigureServices(services => services.AddSingleton<ISettingsProvider, SettingsProvider>());
        }
    }
}