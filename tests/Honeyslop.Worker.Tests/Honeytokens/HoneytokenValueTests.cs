using Honeyslop.Worker.Honeytokens;

namespace Honeyslop.Worker.Tests.Honeytokens;

[TestClass]
public sealed class HoneytokenValueTests
{
    [TestMethod]
    public void Create_StaysInTheRangeAndMixesLettersWithDigits()
    {
        var values = Enumerable.Range(0, 2000).Select(_ => HoneytokenValue.Create(6, 10)).ToArray();

        CollectionAssert.AreEquivalent(new[] { 6, 7, 8, 9, 10 }, values.Select(x => x.Length).Distinct().ToArray());
        Assert.IsTrue(values.All(x => x.Any(char.IsAsciiDigit) && x.Any(char.IsAsciiLetter)));
        Assert.HasCount(values.Length, values.Distinct());
    }
}
