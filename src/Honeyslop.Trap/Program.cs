using System.Runtime.CompilerServices;
using Honeyslop.Common;
using Honeyslop.Data;
using Honeyslop.Data.Configuration;
using Honeyslop.Data.Enums;
using Honeyslop.Trap.Caching;
using Honeyslop.Trap.Caching.Internals;
using Honeyslop.Trap.Configuration;
using Honeyslop.Trap.Generation;
using Honeyslop.Trap.Generation.Internals;
using Honeyslop.Trap.Handlers;
using Honeyslop.Trap.Handlers.Internals;
using Honeyslop.Trap.Hits;
using Honeyslop.Trap.Hits.Internals;
using Honeyslop.Trap.Options;
using Honeyslop.Trap.Requests;
using Honeyslop.Trap.Requests.Internals;
using Honeyslop.Trap.Settings;
using Honeyslop.Trap.Settings.Internals;
using Microsoft.AspNetCore.HttpOverrides;
using Prometheus;
using IPNetwork = System.Net.IPNetwork;

[assembly: InternalsVisibleTo("Honeyslop.Trap.Tests")]
[assembly: InternalsVisibleTo("DynamicProxyGenAssembly2")]

Metrics.SuppressDefaultMetrics();
await Host.CreateDefaultBuilder(args)
    .ConfigureWebHostDefaults(builder =>
        builder
            .AddGlobalCancellationToken()
            .AddJsonConsoleLogging()
            .AddDatabase(AppConfiguration.DbConnectionString)
            .AddSettingsCache()
            .AddPresence(AppConfiguration.InstanceName, _ => new Dictionary<ComponentKind, string?>
            {
                [ComponentKind.Trap] = BuildInfo.Commit,
            })
            .ConfigureKestrel(options => options.AddServerHeader = false)
            .ConfigureServices(services =>
            {
                services
                    .AddSingleton(TimeProvider.System)
                    .AddSingleton<IRequestClassifier, RequestClassifier>()
                    .AddSingleton<IStaticEntry, StaticEntry>()
                    .AddSingleton<IResponseCache, ResponseCache>()
                    .AddSingleton<IEntryWatcher, EntryWatcher>()
                    .AddSingleton<IHostedService>(serviceProvider =>
                        (IHostedService)serviceProvider.GetRequiredService<IEntryWatcher>()
                    )
                    .AddSingleton<IHitCounter, HitCounter>()
                    .AddSingleton<IClientSettings, ClientSettings>()
                    .AddSingleton<IRequestLog, RequestLog>()
                    .AddHostedService<RequestLogWriter>()
                    .AddScoped<ITrapHandler, TrapHandler>()
                    .AddHostedService<HitFlushService>()
                    .AddHostedService<ChangeListener>()
                    .AddHealthChecks();
                services
                    .AddOptions<TrapOptions>()
                    .Configure(x =>
                    {
                        x.InstanceName = AppConfiguration.InstanceName;
                        x.MaxWaiters = GenerationConfiguration.MaxWaiters;
                        x.MaxRequestBodyBytes = GenerationConfiguration.MaxRequestBodyBytes;
                        x.MemoryCacheDuration = TimeSpan.FromSeconds(GenerationConfiguration.MemoryCacheSeconds);
                        x.MemoryCacheSizeLimit = GenerationConfiguration.MemoryCacheMegabytes * 1024L * 1024L;
                        x.HitFlushInterval = TimeSpan.FromSeconds(GenerationConfiguration.HitFlushSeconds);
                        ServingConfiguration.Apply(x.Requests);
                        x.ResponseDelay = TimeSpan.FromMilliseconds(ServingConfiguration.ResponseDelayMilliseconds);
                        x.NoiseDirectory = AppConfiguration.NoiseDirectory;
                    });
                services.Configure<ForwardedHeadersOptions>(x =>
                {
                    x.ForwardedHeaders = ForwardedHeaders.XForwardedFor | ForwardedHeaders.XForwardedProto;
                    x.KnownIPNetworks.Clear();
                    x.KnownProxies.Clear();
                    foreach (
                        var network in AppConfiguration.TrustedNetworks.Split(
                            ',',
                            StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries
                        )
                    )
                        x.KnownIPNetworks.Add(IPNetwork.Parse(network));
                });
            })
            .Configure(app =>
                app.UseForwardedHeaders()
                    .MapWhen(
                        context => context.Connection.LocalPort == AppConfiguration.TrapPort,
                        trap =>
                            trap.Run(context =>
                                context.RequestServices.GetRequiredService<ITrapHandler>().HandleAsync(context)
                            )
                    )
                    .UseRouting()
                    .UseEndpoints(endpoints => endpoints.MapMetrics())
                    .UseHealthChecks("/health")
            )
            .UseUrls($"http://+:{AppConfiguration.TrapPort}", $"http://+:{AppConfiguration.ManagementPort}")
    )
    .Build()
    .RunAsync();
