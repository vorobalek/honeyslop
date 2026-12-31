using System.Text;
using Honeyslop.Data.Entities;
using Honeyslop.Data.Enums;
using Honeyslop.Data.Honeytokens;

namespace Honeyslop.Data.Tests;

[TestClass]
public sealed class RequestTextTests
{
    private const string Value = "wJa/lr+Xu=tn";

    [TestMethod]
    [DataRow("/a?b=c", null, null, null, HoneytokenFields.None)]
    [DataRow("/wJa/lr+Xu=tn", null, null, null, HoneytokenFields.Path)]
    [DataRow("/?key=wJa%2Flr%2BXu%3dtn", null, null, null, HoneytokenFields.Query)]
    [DataRow("/", "X-Key: wJa/lr+Xu=tn", null, null, HoneytokenFields.Headers)]
    [DataRow("/", null, "a=1; session=wJa/lr+Xu=tn", null, HoneytokenFields.Cookies)]
    [DataRow("/", null, null, """{"key":"wJa\/lr\u002bXu=tn"}""", HoneytokenFields.Body)]
    [DataRow("/", null, null, "key=wJa%2Flr%2BXu%3Dtn&x=1", HoneytokenFields.Body)]
    [DataRow("/wJa/lr+Xu=tn", null, null, "wJa/lr+Xu=tn", HoneytokenFields.Path | HoneytokenFields.Body)]
    [DataRow("/WJA/LR+XU=TN", null, null, null, HoneytokenFields.None)]
    public void Find_TellsWhereTheValueIsHoweverItIsWritten(
        string target,
        string? headers,
        string? cookies,
        string? body,
        HoneytokenFields expected
    )
    {
        Assert.AreEqual(expected, new RequestText("a.example", target, headers, cookies, body).Find(Value));
    }

    [TestMethod]
    public void Find_PasswordOfBasicCredentials_IsInTheHeaders()
    {
        var credentials = Convert.ToBase64String(Encoding.UTF8.GetBytes($"admin:{Value}"));

        Assert.AreEqual(
            HoneytokenFields.Headers,
            new RequestText("a.example", "/", $"Accept: */*\nauthorization: Basic {credentials}", null, null).Find(
                Value
            )
        );
    }

    [TestMethod]
    public void Find_PathWithItsQuery_IsInTheQuery()
    {
        Assert.AreEqual(
            HoneytokenFields.Query,
            new RequestText("a.example", "/backup?id=42&x=1", null, null, null).Find("/backup?id=42")
        );
    }

    [TestMethod]
    public void Find_HostInAnyCase()
    {
        Assert.AreEqual(
            HoneytokenFields.Host,
            new RequestText("vault.example", "/", null, null, null).Find("Vault.Example")
        );
    }

    [TestMethod]
    public void Find_ValueOfSeveralLines_WhateverEndsThem()
    {
        Assert.AreEqual(
            HoneytokenFields.Body,
            new RequestText("a.example", "/", null, null, "x\r\nfirst\r\nsecond").Find("first\nsecond")
        );
        Assert.AreEqual(
            HoneytokenFields.Body,
            new RequestText("a.example", "/", null, null, """{"key":"first\nsecond"}""").Find("first\nsecond")
        );
    }

    [TestMethod]
    public void Of_LoggedRequest_TellsTheCookiesFromTheOtherHeaders()
    {
        var text = RequestText.Of(
            new RequestRecord
            {
                Host = "a.example",
                Target = "/",
                Headers = "Accept: */*\nCookie: tracking-id=…\nX-Key: k-12345\n",
            }
        );

        Assert.AreEqual(HoneytokenFields.Cookies, text.Find("tracking-id"));
        Assert.AreEqual(HoneytokenFields.Headers, text.Find("k-12345"));
    }
}
