using Honeyslop.Data.Contracts;
using Honeyslop.Data.Entities;
using Honeyslop.Data.Repositories;
using Honeyslop.Worker.Honeytokens.Internals;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;
using Moq;

namespace Honeyslop.Worker.Tests.Honeytokens;

[TestClass]
public sealed class HoneytokenIssuerTests
{
    private readonly Mock<IHoneytokenRepository> _repository = new();

    [TestMethod]
    public async Task Create_TurnedOff_IsNull()
    {
        Assert.IsNull(await CreateAsync(new Entry(), false));
        _repository.VerifyNoOtherCalls();
    }

    [TestMethod]
    [DataRow(0, true)]
    [DataRow(1, true)]
    [DataRow(2, false)]
    public async Task Create_LastAttempt_DoesNotRequireIt(int attempts, bool isRequired)
    {
        var bait = await CreateAsync(new Entry { Attempts = attempts }, true);

        Assert.AreEqual(isRequired, bait!.Required);
    }

    [TestMethod]
    public async Task Create_ValueInUse_TakesAnother()
    {
        var asked = new List<string>();
        _repository
            .Setup(x => x.GetByValueOrDefaultAsync(It.IsAny<string>(), It.IsAny<CancellationToken>()))
            .Callback<string, CancellationToken>((value, _) => asked.Add(value))
            .ReturnsAsync(() => asked.Count == 1 ? new Honeytoken() : null);

        var bait = await CreateAsync(new Entry(), true);

        Assert.HasCount(2, asked);
        Assert.AreEqual(asked[1], bait!.Value);
    }

    [TestMethod]
    public async Task Store_ValueTakenInTheMeantime_IsNull()
    {
        _repository
            .Setup(x => x.TryAddAsync(It.IsAny<Honeytoken>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(false);

        Assert.IsNull(await Issuer().StoreAsync("k7Rw2mXq", DateTimeOffset.UnixEpoch, CancellationToken.None));
    }

    [TestMethod]
    public async Task Withdraw_Fails_IsOnlyLogged()
    {
        _repository
            .Setup(x => x.DeleteAsync(It.IsAny<IReadOnlyCollection<long>>(), It.IsAny<CancellationToken>()))
            .ThrowsAsync(new InvalidOperationException());

        await Issuer().WithdrawAsync(new Honeytoken { Id = 7 });

        _repository.Verify(
            x => x.DeleteAsync(It.Is<IReadOnlyCollection<long>>(y => y.Single() == 7), It.IsAny<CancellationToken>()),
            Times.Once
        );
    }

    private Task<Worker.Honeytokens.Bait?> CreateAsync(Entry entry, bool isEnabled)
    {
        return Issuer()
            .CreateAsync(entry, new HoneyslopSettings { AutoHoneytokensEnabled = isEnabled }, CancellationToken.None);
    }

    private HoneytokenIssuer Issuer()
    {
        return new HoneytokenIssuer(
            _repository.Object,
            Options.Create(new WorkerOptions { InstanceName = "test", MaxAttempts = 3 }),
            NullLogger<HoneytokenIssuer>.Instance
        );
    }
}
