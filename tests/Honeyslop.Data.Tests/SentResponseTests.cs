using Honeyslop.Data.Entities;
using Honeyslop.Data.Enums;
using Honeyslop.Data.Responses;

namespace Honeyslop.Data.Tests;

[TestClass]
public sealed class SentResponseTests
{
    private static readonly Entry Ready = new()
    {
        Id = 5,
        ResponseStatus = 203,
        ResponseHeaders =
        [
            new ResponseHeader
            {
                Name = "Server",
                Value = "Apache"
            }
        ],
        ResponseBody = "KEY=1"
    };

    [TestMethod]
    [DataRow(RequestOutcome.Hit, null)]
    [DataRow(RequestOutcome.Generated, true)]
    [DataRow(RequestOutcome.Abandoned, true)]
    [DataRow(RequestOutcome.Abandoned, null)]
    public void To_AnsweredFromAnEntry_IsTheEntryAndTheHeadersTheTrapAdds(RequestOutcome outcome, bool? started)
    {
        var sent = SentResponse.To(Request(outcome, 200, started), Ready)!;

        Assert.AreEqual(203, sent.Status);
        Assert.AreEqual("KEY=1", sent.Body);
        Assert.AreEqual("Server Content-Security-Policy X-Content-Type-Options", string.Join(' ', sent.Headers.Select(x => x.Name)));
    }

    [TestMethod]
    public void To_Fallback_IsThePageOfItsStatusWhateverTheEntryBecameLater()
    {
        Assert.Contains("404 Not Found", SentResponse.To(Request(RequestOutcome.Fallback, 404), Ready)!.Body!);
    }

    [TestMethod]
    public void To_Head_HasNoBody()
    {
        Assert.IsNull(SentResponse.To(Request(RequestOutcome.Hit, 200, method: "HEAD"), Ready)!.Body);
        Assert.IsNull(SentResponse.To(Request(RequestOutcome.Static, 404, method: "HEAD"), null)!.Body);
    }

    [TestMethod]
    public void To_Noise_TellsTheTier()
    {
        var request = Request(RequestOutcome.Noise, 200);
        request.Noise = NoiseTier.Tier2;

        Assert.AreEqual(NoiseTier.Tier2, SentResponse.To(request, Ready)!.Noise);
    }

    [TestMethod]
    [DataRow(RequestOutcome.Waiting, null)]
    [DataRow(RequestOutcome.Error, true)]
    [DataRow(RequestOutcome.Abandoned, false)]
    public void To_NothingWasSent_IsNull(RequestOutcome outcome, bool? started)
    {
        Assert.IsNull(SentResponse.To(Request(outcome, 499, started), Ready));
    }

    private static RequestRecord Request(RequestOutcome outcome, int status, bool? started = null, string method = "GET")
    {
        return new RequestRecord
        {
            Method = method,
            Outcome = outcome,
            ResponseStatus = status,
            ResponseStarted = started,
            EntryId = 5
        };
    }
}
