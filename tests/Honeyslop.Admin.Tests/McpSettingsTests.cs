using System.Text.Json;
using Honeyslop.Admin.Core.Contracts;
using Honeyslop.Admin.Mcp;
using Honeyslop.Data.Contracts;

namespace Honeyslop.Admin.Tests;

[TestClass]
public sealed class McpSettingsTests
{
    [TestMethod]
    public void GetSettings_OmitsUnsetSenderNameAndKeepsConfiguredName()
    {
        var settings = new SettingsDto(HoneyslopSettings.Default, "test", 0, "x", null, null, "Alice");

        var result = JsonSerializer.SerializeToElement(settings, WebHostBuilderExtensions.ToolJsonOptions);

        Assert.IsFalse(result.TryGetProperty("defaultSenderName", out _));
        Assert.AreEqual("Alice", result.GetProperty("personalSenderName").GetString());
        Assert.AreEqual(0, result.GetProperty("defaultResponseDelayMilliseconds").GetInt32());
    }
}
