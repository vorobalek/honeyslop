using Honeyslop.Admin.Core.Access;
using Honeyslop.Admin.Core.Contracts;
using Honeyslop.Data.Enums;
using Honeyslop.Data.Presence;
using Honeyslop.Data.Repositories;
using Honeyslop.Llm;
using Microsoft.Extensions.Options;

namespace Honeyslop.Admin.Core.Services.Internals;

internal sealed class VersionsService(
    IComponentInstanceRepository instanceRepository,
    ILlmEndpointProvider endpointProvider,
    ILlmClient llmClient,
    IOptions<LlmOptions> llmOptions,
    IAccessGuard access,
    IServerTimeRepository serverTime
) : IVersionsService
{
    public async Task<VersionsDto> GetAsync(CancellationToken cancellationToken)
    {
        await access.EnsureCanReadAsync(cancellationToken);
        var threshold = await serverTime.GetNowAsync(cancellationToken) - PresenceOptions.Expiration;
        var instances = await instanceRepository.GetAllAsync(cancellationToken);
        var replicas = instances
            .Where(x => x.Component == ComponentKind.Migrator || x.SeenAt >= threshold)
            .ToLookup(x => x.Component, x => new ReplicaDto(x.Name, x.Commit));
        var generators = await GetGeneratorsAsync(cancellationToken);
        return new VersionsDto([
            .. Enum.GetValues<ComponentKind>()
                .Select(x => new ComponentDto(x, x == ComponentKind.Generator ? generators : [.. replicas[x]])),
        ]);
    }

    private async Task<ReplicaDto[]> GetGeneratorsAsync(CancellationToken cancellationToken)
    {
        if (llmOptions.Value.Urls.Count == 0)
            return [];
        var endpoints = await endpointProvider.GetEndpointsAsync(cancellationToken);
        return await Task.WhenAll(
            endpoints.Select(async x => new ReplicaDto(
                x.Name,
                await llmClient.GetCommitAsync(x.Url, cancellationToken)
            ))
        );
    }
}
