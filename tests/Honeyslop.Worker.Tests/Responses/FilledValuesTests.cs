using Honeyslop.Worker.Responses;

namespace Honeyslop.Worker.Tests.Responses;

[TestClass]
public sealed class FilledValuesTests
{
    private readonly FilledValues _values = new("/run?id=sent1", "k7Rw2mXq");

    [TestMethod]
    public void Once_RepeatedValue_IsFilledOnce()
    {
        var count = 0;

        var all = Enumerable.Range(0, 3).Select(_ => _values.Once("secret", _ => $"new{++count}")).ToArray();

        CollectionAssert.AreEqual(new[] { "new1", "new1", "new1" }, all);
    }

    [TestMethod]
    [DataRow("sent1")]
    [DataRow("1a2b3ck7Rw2mXq")]
    public void Once_SentValueOrHoneytoken_IsKept(string value)
    {
        Assert.AreEqual(value, _values.Once(value, _ => "new"));
    }
}
