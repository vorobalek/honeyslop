using System.Text.Json;
using Honeyslop.Admin.Core.Clients;
using Honeyslop.Admin.Core.Contracts;
using Honeyslop.Admin.Core.Enums;
using Honeyslop.Admin.Core.Exceptions;
using Honeyslop.Admin.Core.Services.Internals;
using Honeyslop.Data.Contracts;
using Honeyslop.Data.Entities;
using Honeyslop.Data.Enums;
using Honeyslop.Data.Repositories;
using Moq;

namespace Honeyslop.Admin.Core.Tests.Services;

[TestClass]
public sealed class RequestsServiceTests
{
    private static readonly DateTimeOffset Start = new(2026, 11, 18, 0, 0, 0, TimeSpan.Zero);

    [TestMethod]
    public async Task GetBreakdownAsync_ByCountry_AddsUpTheAddressesOfEachCountry()
    {
        var repository = new Mock<IRequestRepository>();
        repository
            .Setup(x =>
                x.GetBreakdownAsync(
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
                    RequestDimension.Client,
                    int.MaxValue,
                    It.IsAny<CancellationToken>()
                )
            )
            .ReturnsAsync([
                Bucket("192.0.2.1", 5, Start, Start.AddHours(1)),
                Bucket("192.0.2.2", 3, Start.AddHours(-1), Start),
                Bucket("198.51.100.1", 4, Start, Start),
                Bucket("203.0.113.1", 1, Start, Start),
            ]);
        repository
            .Setup(x =>
                x.CountAsync(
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
                    It.IsAny<long?>(),
                    It.IsAny<CancellationToken>()
                )
            )
            .ReturnsAsync(13);
        var countries = new Mock<ICountryLookup>();
        countries
            .Setup(x => x.Find(It.Is<string>(ip => ip.StartsWith("192.", StringComparison.Ordinal))))
            .Returns(new CountryDto("DE", "Germany"));
        countries.Setup(x => x.Find("198.51.100.1")).Returns(new CountryDto("NL", "The Netherlands"));
        var service = Service(repository, Viewers.Operator, countries.Object);

        var breakdown = await service.GetBreakdownAsync(
            new RequestsBreakdownQuery(new RequestFilter(), BreakdownDimension.Country, 2),
            CancellationToken.None
        );

        Assert.AreEqual(13, breakdown.Requests);
        CollectionAssert.AreEqual(
            new[]
            {
                new RequestGroupDto("DE", new CountryDto("DE", "Germany"), 8, 2, Start.AddHours(-1), Start.AddHours(1)),
                new RequestGroupDto("NL", new CountryDto("NL", "The Netherlands"), 4, 1, Start, Start),
            },
            breakdown.Groups
        );
    }

    [TestMethod]
    public async Task GetAsync_Cookies_AreForOperatorsOnly()
    {
        var record = new RequestRecord
        {
            Id = 3,
            ClientIp = "192.0.2.1",
            Method = "GET",
            Headers = "Cookie: session=…",
            Cookies = "session=s3cret",
        };
        var repository = new Mock<IRequestRepository>();
        repository.Setup(x => x.GetByIdOrDefaultAsync(3, It.IsAny<CancellationToken>())).ReturnsAsync(record);

        var asOperator = await Service(repository, Viewers.Operator).GetAsync(3, CancellationToken.None);
        var asAnonymous = await Service(repository, ViewerDto.Anonymous).GetAsync(3, CancellationToken.None);

        Assert.AreEqual("session=s3cret", asOperator!.Cookies);
        Assert.IsNull(asAnonymous!.Cookies);
        Assert.DoesNotContain("s3cret", JsonSerializer.Serialize(asAnonymous));
    }

    [TestMethod]
    public async Task GetPageAsync_TellsWhichRequestsHaveHoneytokens()
    {
        var repository = new Mock<IRequestRepository>();
        repository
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
            .ReturnsAsync([
                new RequestRecord { Id = 4, ClientIp = "192.0.2.1" },
                new RequestRecord { Id = 3, ClientIp = "192.0.2.1" },
            ]);
        var honeytokens = new Mock<IHoneytokenRepository>();
        honeytokens
            .Setup(x =>
                x.GetFoundAsync(
                    It.Is<IReadOnlyCollection<long>>(ids => ids.SequenceEqual(new long[] { 4, 3 })),
                    It.IsAny<CancellationToken>()
                )
            )
            .ReturnsAsync([
                new FoundHoneytoken
                {
                    RequestId = 3,
                    HoneytokenId = 7,
                    Value = "s3cret",
                    Found = HoneytokenFields.Query | HoneytokenFields.Body,
                },
            ]);

        var page = await Service(repository, ViewerDto.Anonymous, honeytokens: honeytokens.Object)
            .GetPageAsync(new RequestsQuery(new RequestFilter()), CancellationToken.None);

        var (id, found) = page.Honeytokens.Single();
        Assert.AreEqual(3, id);
        Assert.AreEqual(
            (7L, "s3cret", "Query Body"),
            found.Select(x => (x.Id, x.Value, string.Join(' ', x.Found))).Single()
        );
    }

    [TestMethod]
    public async Task DeleteAsync_TakesAnOperator()
    {
        var repository = new Mock<IRequestRepository>();
        repository.Setup(x => x.DeleteAsync(new long[] { 3, 4 }, It.IsAny<CancellationToken>())).ReturnsAsync(2);

        await Assert.ThrowsExactlyAsync<AccessDeniedException>(async () =>
            await Service(repository, ViewerDto.Anonymous).DeleteAsync([3, 4], CancellationToken.None)
        );
        repository.VerifyNoOtherCalls();
        Assert.AreEqual(2, await Service(repository, Viewers.Operator).DeleteAsync([3, 4], CancellationToken.None));
    }

    private static RequestsService Service(
        Mock<IRequestRepository> repository,
        ViewerDto viewer,
        ICountryLookup? countries = null,
        IHoneytokenRepository? honeytokens = null
    )
    {
        return new RequestsService(
            repository.Object,
            Mock.Of<IEntryRepository>(),
            honeytokens ?? Mock.Of<IHoneytokenRepository>(),
            Mock.Of<IClientDelayRepository>(),
            Mock.Of<IClientProbeRepository>(),
            Mock.Of<ISettingsRepository>(x =>
                x.GetAsync(null, It.IsAny<CancellationToken>()) == Task.FromResult(new Settings())
            ),
            Mock.Of<IClientFavoriteRepository>(),
            countries ?? Mock.Of<ICountryLookup>(),
            Viewers.Guard(viewer),
            Viewers.ServerTime(DateTimeOffset.UnixEpoch)
        );
    }

    private static RequestBucket Bucket(string key, int requests, DateTimeOffset first, DateTimeOffset last)
    {
        return new RequestBucket
        {
            Key = key,
            Requests = requests,
            Clients = 1,
            FirstSeenAt = first,
            LastSeenAt = last,
        };
    }
}
