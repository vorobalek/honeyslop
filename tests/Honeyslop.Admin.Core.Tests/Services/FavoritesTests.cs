using Honeyslop.Admin.Core.Clients;
using Honeyslop.Admin.Core.Contracts;
using Honeyslop.Admin.Core.Options;
using Honeyslop.Admin.Core.Services;
using Honeyslop.Admin.Core.Services.Internals;
using Honeyslop.Data.Contracts;
using Honeyslop.Data.Entities;
using Honeyslop.Data.Enums;
using Honeyslop.Data.Repositories;
using Honeyslop.Data.Requests;
using Moq;

namespace Honeyslop.Admin.Core.Tests.Services;

[TestClass]
public sealed class FavoritesTests
{
    private const string Favorite = "192.0.2.1";
    private const string Ordinary = "198.51.100.1";
    private readonly Mock<IClientFavoriteRepository> _favorites = new();
    private readonly Mock<ISettingsRepository> _settings = new();

    public FavoritesTests()
    {
        _favorites
            .Setup(x => x.GetAnyOfAsync(It.IsAny<IReadOnlyCollection<string>>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(
                (IReadOnlyCollection<string> clientIps, CancellationToken _) =>
                    clientIps.Contains(Favorite) ? [Favorite] : []
            );
        _settings
            .Setup(x => x.GetAsync(It.IsAny<string?>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(new Settings { Honeyslop = HoneyslopSettings.Default });
    }

    [TestMethod]
    [DataRow(Favorite, true)]
    [DataRow(Ordinary, false)]
    public async Task GetAsync_TellsWhetherTheClientOfARequestReportOrEntryIsAFavorite(string ip, bool favorite)
    {
        var requests = new Mock<IRequestRepository>();
        requests.Setup(x => x.GetByIdOrDefaultAsync(1, It.IsAny<CancellationToken>())).ReturnsAsync(Request(ip));
        var reports = new Mock<IAbuseReportRepository>();
        reports.Setup(x => x.GetByIdOrDefaultAsync(1, It.IsAny<CancellationToken>())).ReturnsAsync(Report(ip));
        var entries = new Mock<IEntryRepository>();
        entries
            .Setup(x => x.GetByIdOrDefaultAsync(1, It.IsAny<CancellationToken>()))
            .ReturnsAsync(new Entry { Id = 1, ClientIp = ip });

        Assert.AreEqual(favorite, (await Requests(requests).GetAsync(1, CancellationToken.None))!.Favorite);
        Assert.AreEqual(favorite, (await Reports(reports).GetAsync(1, CancellationToken.None))!.Favorite);
        Assert.AreEqual(favorite, (await Entries(entries).GetAsync(1, CancellationToken.None))!.Favorite);
    }

    [TestMethod]
    public async Task GetPageAsync_ListsTheFavoritesAmongTheClientsOfThePage()
    {
        var requests = new Mock<IRequestRepository>();
        requests
            .Setup(x =>
                x.GetPageAsync(
                    It.IsAny<string?>(),
                    It.IsAny<string?>(),
                    It.IsAny<string?>(),
                    It.IsAny<IReadOnlyCollection<RequestOutcome>?>(),
                    It.IsAny<long?>(),
                    It.IsAny<long?>(),
                    It.IsAny<string?>(),
                    It.IsAny<string?>(),
                    It.IsAny<DateTimeOffset?>(),
                    It.IsAny<DateTimeOffset?>(),
                    It.IsAny<RequestOrder>(),
                    It.IsAny<SortDirection>(),
                    It.IsAny<int>(),
                    It.IsAny<int>(),
                    It.IsAny<CancellationToken>()
                )
            )
            .ReturnsAsync([Request(Favorite), Request(Ordinary), Request(Favorite)]);
        var reports = new Mock<IAbuseReportRepository>();
        reports
            .Setup(x =>
                x.GetPageAsync(
                    It.IsAny<ReportOrder>(),
                    It.IsAny<SortDirection>(),
                    It.IsAny<int>(),
                    It.IsAny<int>(),
                    It.IsAny<CancellationToken>()
                )
            )
            .ReturnsAsync([Report(Favorite), Report(Ordinary)]);

        CollectionAssert.AreEqual(
            new[] { Favorite },
            (
                await Requests(requests).GetPageAsync(new RequestsQuery(new RequestFilter()), CancellationToken.None)
            ).Favorites
        );
        CollectionAssert.AreEqual(
            new[] { Favorite },
            (await Reports(reports).GetPageAsync(new ReportsQuery(), CancellationToken.None)).Favorites
        );
    }

    private IRequestsService Requests(Mock<IRequestRepository> repository)
    {
        return new RequestsService(
            repository.Object,
            Mock.Of<IEntryRepository>(),
            Mock.Of<IHoneytokenRepository>(),
            Mock.Of<IClientDelayRepository>(),
            Mock.Of<IClientProbeRepository>(),
            _settings.Object,
            _favorites.Object,
            Mock.Of<ICountryLookup>(),
            Viewers.Guard(Viewers.Operator),
            Viewers.ServerTime(DateTimeOffset.UnixEpoch)
        );
    }

    private IReportsService Reports(Mock<IAbuseReportRepository> repository)
    {
        return new ReportsService(
            repository.Object,
            Mock.Of<IAbuseReportBounceRepository>(),
            Mock.Of<IBlockedAbuseContactRepository>(),
            _favorites.Object,
            Mock.Of<ICountryLookup>(),
            Microsoft.Extensions.Options.Options.Create(new AbuseReportOptions()),
            Viewers.Guard(Viewers.Operator),
            Viewers.ServerTime(DateTimeOffset.UnixEpoch)
        );
    }

    private IEntriesService Entries(Mock<IEntryRepository> repository)
    {
        return new EntriesService(
            repository.Object,
            Mock.Of<IGenerationOutputStore>(),
            _favorites.Object,
            Mock.Of<ICountryLookup>(),
            Viewers.Guard(Viewers.Operator),
            Viewers.ServerTime(DateTimeOffset.UnixEpoch),
            _settings.Object,
            Microsoft.Extensions.Options.Options.Create(new RequestRules()),
            Microsoft.Extensions.Options.Options.Create(new ResponseDelayOptions())
        );
    }

    private static RequestRecord Request(string ip)
    {
        return new RequestRecord { Id = 1, ClientIp = ip };
    }

    private static AbuseReport Report(string ip)
    {
        return new AbuseReport
        {
            Id = 1,
            ClientIp = ip,
            Recipients = [],
        };
    }
}
