using Honeyslop.Admin.Core.Services.Internals;
using Honeyslop.Data.Entities;
using Honeyslop.Data.Enums;
using Honeyslop.Data.Repositories;
using Honeyslop.Llm;
using Honeyslop.Llm.Contracts;
using Microsoft.Extensions.Options;
using Moq;

namespace Honeyslop.Admin.Core.Tests.Services;

[TestClass]
public sealed class VersionsServiceTests
{
    private static readonly DateTimeOffset Now = new(2026, 12, 30, 12, 0, 0, TimeSpan.Zero);

    [TestMethod]
    public async Task GetAsync_ListsLiveReplicasTheLastMigrationAndTheGenerators()
    {
        var url = new Uri("http://10.0.0.1:8080/");
        var instances = new Mock<IComponentInstanceRepository>();
        instances
            .Setup(x => x.GetAllAsync(It.IsAny<CancellationToken>()))
            .ReturnsAsync([
                Instance(ComponentKind.Worker, "worker-live", TimeSpan.FromSeconds(20)),
                Instance(ComponentKind.Worker, "worker-gone", TimeSpan.FromMinutes(2)),
                Instance(ComponentKind.Migrator, "migrator", TimeSpan.FromDays(9)),
            ]);
        var endpoints = new Mock<ILlmEndpointProvider>();
        endpoints
            .Setup(x => x.GetEndpointsAsync(It.IsAny<CancellationToken>()))
            .ReturnsAsync([new LlmEndpoint("llm-0", url)]);
        var llm = new Mock<ILlmClient>();
        llm.Setup(x => x.GetCommitAsync(url, It.IsAny<CancellationToken>())).ReturnsAsync("abcdef0");
        var sut = new VersionsService(
            instances.Object,
            endpoints.Object,
            llm.Object,
            new OptionsWrapper<LlmOptions>(new LlmOptions { Urls = [url] }),
            Viewers.Guard(Viewers.Operator),
            Viewers.ServerTime(Now)
        );

        var versions = await sut.GetAsync(CancellationToken.None);

        CollectionAssert.AreEqual(Enum.GetValues<ComponentKind>(), versions.Components.Select(x => x.Kind).ToArray());
        CollectionAssert.AreEqual(
            new[] { "Worker worker-live 51faebb", "Generator llm-0 abcdef0", "Migrator migrator 51faebb" },
            versions.Components.SelectMany(x => x.Replicas.Select(y => $"{x.Kind} {y.Name} {y.Commit}")).ToArray()
        );
    }

    private static ComponentInstance Instance(ComponentKind component, string name, TimeSpan ago)
    {
        return new ComponentInstance
        {
            Component = component,
            Name = name,
            Commit = "51faebb",
            StartedAt = Now - ago,
            SeenAt = Now - ago,
        };
    }
}
