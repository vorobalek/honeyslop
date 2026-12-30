using Honeyslop.Common;

namespace Honeyslop.Migrator.Configuration;

public static class AppConfiguration
{
    public static readonly string InstanceName = "POD_NAME"
        .GetEnvironmentValueWithFallback(Environment.MachineName);

    public static readonly string? DbConnectionString = "DB_CONNECTION_STRING"
        .EnvironmentValue;
}