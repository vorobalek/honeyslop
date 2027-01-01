using Honeyslop.Worker.Profiling;
using Honeyslop.Worker.Profiling.Internals.Rules;
using Honeyslop.Worker.Responses;
using Honeyslop.Worker.Responses.Internals.Handlers;
using Honeyslop.Worker.Responses.Internals.PlaceholderRules;

namespace Honeyslop.Worker.Tests.Generation;

// The places where the order is not a matter of taste.
[TestClass]
public sealed class ServiceCollectionExtensionsTests
{
    [TestMethod]
    public void Handlers_RunInAnOrderTheyCanWorkIn()
    {
        var order = Types<IResponseHandler>();

        Assert.AreEqual(typeof(NotFoundHandler), order[0]);
        AssertOrder(order, typeof(EscapesHandler), typeof(PlaceholderHandler), typeof(LeftoverHandler));
        AssertOrder(
            order,
            typeof(HeaderHandler),
            typeof(ContentTypeHandler),
            typeof(OwnHostHandler),
            typeof(HoneytokenHandler),
            typeof(LengthHandler),
            typeof(HoneytokenCheckHandler)
        );
    }

    [TestMethod]
    public void PlaceholderRules_EndWithThePrivateKey()
    {
        Assert.AreEqual(typeof(PrivateKeyRule), Types<IPlaceholderRule>()[^1]);
    }

    [TestMethod]
    public void ProfileRules_AskForWhatTheClientTriesFirst()
    {
        var order = Types<IProfileRule>();

        AssertOrder(
            order,
            typeof(AttackRule),
            typeof(BinaryFileRule),
            typeof(ExposedFileRule),
            typeof(SoftwareRule),
            typeof(FileRule)
        );
    }

    private static Type[] Types<T>()
    {
        return [.. ResponseServices.All<T>().Select(x => x!.GetType())];
    }

    private static void AssertOrder(Type[] order, params Type[] expected)
    {
        CollectionAssert.AreEqual(expected, order.Where(expected.Contains).ToArray());
    }
}
