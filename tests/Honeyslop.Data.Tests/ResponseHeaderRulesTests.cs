using Honeyslop.Data.Entities;
using Honeyslop.Data.Responses;

namespace Honeyslop.Data.Tests;

[TestClass]
public sealed class ResponseHeaderRulesTests
{
    [TestMethod]
    [DataRow("max-age=60, private", true)]
    [DataRow("a\tb", true)]
    [DataRow("", true)]
    [DataRow("caf\u00e9", false)]
    [DataRow("a\r\nInjected: yes", false)]
    [DataRow("a\u007f", false)]
    public void IsValue_TakesOnlyWhatTheServerCanSend(string value, bool sendable)
    {
        Assert.AreEqual(sendable, ResponseHeaderRules.IsValue(value));
        Assert.IsTrue(ResponseHeaderRules.IsValue(ResponseHeaderRules.CleanValue(value)));
    }

    [TestMethod]
    public void CleanValue_KeepsWhatFits()
    {
        Assert.AreEqual("PHP/8.1Injected", ResponseHeaderRules.CleanValue(" PHP/8.1\r\nInjected \u2713"));
        Assert.AreEqual(
            ResponseHeader.ValueMaxLength,
            ResponseHeaderRules.CleanValue(new string('a', ResponseHeader.ValueMaxLength + 1)).Length
        );
    }

    [TestMethod]
    [DataRow("X-Cache", true)]
    [DataRow("X-Cache\n", false)]
    [DataRow("Bad Header", false)]
    [DataRow("", false)]
    public void IsName_TakesOnlyTokens(string name, bool valid)
    {
        Assert.AreEqual(valid, ResponseHeaderRules.IsName(name));
    }
}
