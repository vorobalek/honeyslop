using Honeyslop.Data.Contracts;
using Honeyslop.Data.Entities;
using Honeyslop.Data.Enums;
using Honeyslop.Data.Honeytokens;
using Honeyslop.Data.Providers;
using Honeyslop.Data.Repositories;
using Honeyslop.Trap.Requests;
using Honeyslop.Trap.Requests.Internals;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging.Abstractions;
using Moq;

namespace Honeyslop.Trap.Tests.Requests;

[TestClass]
public sealed class RequestLogWriterTests
{
    private readonly Mock<IRequestRepository> _requests = new();
    private readonly Mock<IHoneytokenRepository> _honeytokens = new();
    private readonly RequestLog _log = new();
    private readonly List<string> _order = [];

    [TestMethod]
    public async Task Batch_HoneytokensAreReadOnceTheRequestsAreStoredAndFoundInEachOnce()
    {
        RequestHoneytoken[] found = [];
        var nextId = 1L;
        _requests
            .Setup(x => x.AddRangeAsync(It.IsAny<IReadOnlyCollection<RequestRecord>>(), It.IsAny<CancellationToken>()))
            .Callback<IReadOnlyCollection<RequestRecord>, CancellationToken>(
                (records, _) =>
                {
                    foreach (var record in records)
                        record.Id = nextId++;
                    _order.Add("stored");
                }
            )
            .Returns(Task.CompletedTask);
        _honeytokens
            .Setup(x => x.GetAllAsync(It.IsAny<CancellationToken>()))
            .Callback(() => _order.Add("read"))
            .ReturnsAsync([new Honeytoken { Id = 7, Value = "s3cret" }, new Honeytoken { Id = 8, Value = "absent" }]);
        _honeytokens
            .Setup(x =>
                x.AddFoundAsync(It.IsAny<IReadOnlyCollection<RequestHoneytoken>>(), It.IsAny<CancellationToken>())
            )
            .Callback<IReadOnlyCollection<RequestHoneytoken>, CancellationToken>((x, _) => found = [.. x])
            .Returns(Task.CompletedTask);
        var (waiting, other) = (new RequestRecord(), new RequestRecord());
        var text = new RequestText("a.example", "/", null, "session=s3cret", null);
        _log.Add(waiting, text);
        _log.Add(other, new RequestText("a.example", "/", null, null, null));
        _log.Update(waiting, text);

        await WriteAsync();

        CollectionAssert.AreEqual(new[] { "stored", "read" }, _order);
        Assert.AreEqual(
            (1L, 7L, HoneytokenFields.Cookies),
            found.Select(x => (x.RequestId, x.HoneytokenId, x.Found)).Single()
        );
    }

    [TestMethod]
    public async Task Update_OfAStoredRequest_IsNotSearchedAgain()
    {
        _log.Update(new RequestRecord { Id = 5 }, new RequestText("a.example", "/s3cret", null, null, null));

        await WriteAsync();

        _requests.Verify(x =>
            x.UpdateRangeAsync(It.IsAny<IReadOnlyCollection<RequestRecord>>(), It.IsAny<CancellationToken>())
        );
        _honeytokens.Verify(
            x => x.AddFoundAsync(It.IsAny<IReadOnlyCollection<RequestHoneytoken>>(), It.IsAny<CancellationToken>()),
            Times.Never
        );
    }

    // The settings are read last, for delay learning.
    private async Task WriteAsync()
    {
        var settings = new Mock<ISettingsProvider>();
        var written = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        settings
            .Setup(x => x.GetAsync(It.IsAny<CancellationToken>()))
            .Callback(written.SetResult)
            .ReturnsAsync(HoneyslopSettings.Default);
        await using var services = new ServiceCollection()
            .AddSingleton(_requests.Object)
            .AddSingleton(_honeytokens.Object)
            .BuildServiceProvider();
        using var writer = new RequestLogWriter(
            _log,
            services.GetRequiredService<IServiceScopeFactory>(),
            settings.Object,
            NullLogger<RequestLogWriter>.Instance
        );
        await writer.StartAsync(CancellationToken.None);
        await written.Task.WaitAsync(TimeSpan.FromSeconds(10));
        await writer.StopAsync(CancellationToken.None);
    }
}
