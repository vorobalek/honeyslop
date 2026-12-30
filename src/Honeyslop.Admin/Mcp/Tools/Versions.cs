using System.ComponentModel;
using Honeyslop.Admin.Core.Contracts;
using Honeyslop.Admin.Core.Services;
using ModelContextProtocol.Server;

namespace Honeyslop.Admin.Mcp.Tools;

[McpServerToolType]
public sealed class Versions(IVersionsService versionsService)
{
    [McpServerTool(Name = "get_versions", Title = "Get the component versions", ReadOnly = true, Idempotent = true, OpenWorld = true)]
    [Description("Every component of the application with its running replicas and the commit each of them was built from; the migrator shows its last run.")]
    public Task<VersionsDto> GetAsync(CancellationToken cancellationToken = default)
    {
        return versionsService.GetAsync(cancellationToken);
    }
}