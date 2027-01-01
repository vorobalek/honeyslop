using Honeyslop.Data.Entities;
using Honeyslop.Worker.Profiling;
using Honeyslop.Worker.Profiling.Internals;
using Moq;

namespace Honeyslop.Worker.Tests.Profiling;

[TestClass]
public sealed class RequestProfilerRulesTests
{
    private static readonly Entry Asked = new() { Host = "shop.test", Target = "/a?b=1" };
    private static readonly RequestProfile Found = new(ResponseKind.Api, "an API", "nginx");

    private readonly Mock<IProfileRule> _first = new();
    private readonly Mock<IProfileRule> _second = new();

    [TestMethod]
    public void Profile_FirstRuleThatKnowsTheRequest_Counts()
    {
        _first.Setup(x => x.Profile(It.IsAny<RequestFacts>())).Returns(Found);

        Assert.AreEqual(Found, Profile(Asked));
        _second.VerifyNoOtherCalls();
    }

    [TestMethod]
    public void Profile_RuleThatDoesNotKnowIt_LeavesItToTheNext()
    {
        _second.Setup(x => x.Profile(It.Is<RequestFacts>(y => y.Path == "/a" && y.Target == "/a?b=1"))).Returns(Found);

        Assert.AreEqual(Found, Profile(Asked));
    }

    [TestMethod]
    public void Profile_NoRuleKnowsIt_IsAPageOfTheSite()
    {
        var profile = Profile(Asked);

        Assert.AreEqual((ResponseKind.Site, true), (profile.Kind, profile.Refusable));
        StringAssert.StartsWith(profile.Subject, "the page /a of the website shop.test, served by ");
    }

    [TestMethod]
    public void Profile_EntryForStaticFiles_AsksNoRule()
    {
        Assert.AreEqual(ResponseKind.File, Profile(new Entry { ForStatic = true }).Kind);
        _first.VerifyNoOtherCalls();
    }

    private RequestProfile Profile(Entry entry)
    {
        return new RequestProfiler([_first.Object, _second.Object]).Profile(entry);
    }
}
