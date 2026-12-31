using Honeyslop.Admin.Core.Contracts;
using Honeyslop.Admin.Core.Exceptions;
using Honeyslop.Admin.Core.Services.Internals;
using Honeyslop.Data.Contracts;
using Honeyslop.Data.Entities;
using Honeyslop.Data.Enums;
using Honeyslop.Data.Repositories;
using Moq;

namespace Honeyslop.Admin.Core.Tests.Services;

[TestClass]
public sealed class HoneytokensServiceTests
{
    private static readonly DateTimeOffset Now = new(2026, 12, 30, 0, 0, 0, TimeSpan.Zero);

    private readonly Mock<IHoneytokenRepository> _repository = new();

    [TestMethod]
    public async Task CreateAsync_NoFieldsGiven_LooksEverywhereAndInThePast()
    {
        Honeytoken? added = null;
        _repository
            .Setup(x => x.TryAddAsync(It.IsAny<Honeytoken>(), It.IsAny<CancellationToken>()))
            .Callback<Honeytoken, CancellationToken>((x, _) => added = x)
            .ReturnsAsync(true);

        var change = await Service(Viewers.Operator).CreateAsync("  s3cret-value\r\n", null, CancellationToken.None);

        Assert.IsTrue(change.Done);
        Assert.AreEqual("s3cret-value", added!.Value);
        Assert.AreEqual(HoneytokenFields.All, added.Fields);
        Assert.AreEqual(Viewers.Operator.Name, added.CreatedBy);
        Assert.AreEqual(Now, added.CreatedAt);
        Assert.AreEqual(Honeytoken.NothingSearched, added.SearchBelowId);
    }

    [TestMethod]
    [DataRow("abc", nameof(Honeytoken.Value))]
    [DataRow(null, nameof(Honeytoken.Value))]
    [DataRow("long\0enough", nameof(Honeytoken.Value))]
    public async Task CreateAsync_ValueThatCannotBe_IsRefused(string? value, string field)
    {
        var change = await Service(Viewers.Operator).CreateAsync(value, null, CancellationToken.None);

        CollectionAssert.AreEqual(new[] { field }, change.Errors.Keys.ToArray());
        _repository.VerifyNoOtherCalls();
    }

    [TestMethod]
    public async Task CreateAsync_NowhereToLookOrThereAlready_IsRefused()
    {
        _repository
            .Setup(x => x.GetByValueOrDefaultAsync("s3cret-value", It.IsAny<CancellationToken>()))
            .ReturnsAsync(new Honeytoken { Id = 7 });

        var nowhere = await Service(Viewers.Operator).CreateAsync("s3cret-value", [], CancellationToken.None);
        var twice = await Service(Viewers.Operator)
            .CreateAsync("s3cret-value", [HoneytokenFields.Body], CancellationToken.None);

        Assert.IsTrue(nowhere.Errors.ContainsKey(nameof(Honeytoken.Fields)));
        Assert.Contains("7", twice.Errors[nameof(Honeytoken.Value)]);
    }

    [TestMethod]
    public async Task Changes_TakeAnOperator()
    {
        var service = Service(ViewerDto.Anonymous);

        await Assert.ThrowsExactlyAsync<AccessDeniedException>(() =>
            service.CreateAsync("s3cret-value", null, CancellationToken.None)
        );
        await Assert.ThrowsExactlyAsync<AccessDeniedException>(() =>
            service.SetFieldsAsync([1], [HoneytokenFields.Body], CancellationToken.None)
        );
        await Assert.ThrowsExactlyAsync<AccessDeniedException>(async () =>
            await service.DeleteAsync([1], CancellationToken.None)
        );
        _repository.VerifyNoOtherCalls();
    }

    [TestMethod]
    public async Task NoteTextsAsync_PointsOutThoseLookedForThere()
    {
        Honeytoken[] all = [Token(1, "s3cret/value"), Token(2, "elsewhere")];
        _repository.Setup(x => x.GetPossibleInRequestAsync(3, It.IsAny<CancellationToken>())).ReturnsAsync(all);
        _repository.Setup(x => x.GetPossibleInEntryAsync(5, It.IsAny<CancellationToken>())).ReturnsAsync([all[0]]);
        _repository
            .Setup(x => x.GetActivityAsync(It.IsAny<IReadOnlyCollection<long>>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(
                (IReadOnlyCollection<long> ids, CancellationToken _) =>
                    [
                        .. all.Where(x => ids.Contains(x.Id))
                            .Select(x => new HoneytokenActivity
                            {
                                Honeytoken = x,
                                Requests = 4,
                                LastSeenAt = Now,
                            }),
                    ]
            );

        var texts = await Service(Viewers.Operator).NoteTextsAsync(3, null, CancellationToken.None);
        Assert.IsEmpty(texts.Note(null, HoneytokenFields.Body).Marks);
        Assert.IsEmpty(texts.Note("s3cret/value", HoneytokenFields.Headers).Marks);
        Assert.IsEmpty(texts.NoteTarget("/?a=s3cret%2Fvalue").Marks);
        Assert.IsEmpty(await texts.GetHoneytokensAsync(CancellationToken.None));
        var mark = texts.NoteTarget("/s3cret%2Fvalue?a").Marks.Single();
        Assert.AreEqual((1, 15, 1L), (mark.From, mark.To, mark.Hits.Single().HoneytokenId));
        var decoded = texts.NoteTarget("/s3cret%2Fvalue?s3cret%2Fvalue").Decoded.Single();
        Assert.AreEqual("/s3cret/value?s3cret/value", decoded.Text);
        Assert.AreEqual(1, decoded.Marks.Single().From);
        var asOperator = await texts.GetHoneytokensAsync(CancellationToken.None);
        var anonymousTexts = await Service(ViewerDto.Anonymous).NoteTextsAsync(null, 5, CancellationToken.None);
        Assert.HasCount(1, anonymousTexts.Note("key: s3cret%2Fvalue").Marks);
        Assert.IsEmpty(anonymousTexts.Note("s3cret/value", HoneytokenFields.Body).Marks);
        var asAnonymous = await anonymousTexts.GetHoneytokensAsync(CancellationToken.None);

        Assert.AreEqual(1, asOperator.Single().Id);
        Assert.AreEqual("Path Body", string.Join(' ', asOperator.Single().Fields));
        Assert.AreEqual("someone", asOperator.Single().CreatedBy);
        Assert.IsNull(asAnonymous.Single().CreatedBy);
    }

    private HoneytokensService Service(ViewerDto viewer)
    {
        return new HoneytokensService(_repository.Object, Viewers.Guard(viewer), Viewers.ServerTime(Now));
    }

    private static Honeytoken Token(long id, string value)
    {
        return new Honeytoken
        {
            Id = id,
            Value = value,
            Fields = HoneytokenFields.Path | HoneytokenFields.Body,
            CreatedBy = "someone",
            CreatedAt = Now,
        };
    }
}
