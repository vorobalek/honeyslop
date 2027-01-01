using Honeyslop.Data.Entities;
using Honeyslop.Llm.Exceptions;
using Honeyslop.Worker.Llm;
using Honeyslop.Worker.Profiling;
using Honeyslop.Worker.Responses;
using Honeyslop.Worker.Responses.Internals;
using Honeyslop.Worker.Responses.Internals.Handlers;
using Honeyslop.Worker.Responses.Internals.Responders;
using Moq;

namespace Honeyslop.Worker.Tests.Responses;

[TestClass]
public sealed class ResponsePipelineTests
{
    private static readonly GeneratedResponse Page = new(404, [], "the page");

    [TestMethod]
    public void Process_RunsTheHandlersInTheirOrder()
    {
        var response = Process(Appends("a"), Appends("b"));

        Assert.AreEqual("xab", response.Body);
    }

    [TestMethod]
    public void Process_CompleteResponse_SkipsTheOtherHandlers()
    {
        var response = Process(Handler(x => x.Complete(Page)), Appends("b"));

        Assert.AreEqual((404, "the page"), (response.Status, response.Body));
    }

    [TestMethod]
    public void Process_ResponseTurnedDown_StopsThere()
    {
        var next = new Mock<IResponseHandler>();

        Assert.ThrowsExactly<LlmException>(() => Process(Handler(_ => throw new LlmException("No.")), next.Object));
        next.VerifyNoOtherCalls();
    }

    [TestMethod]
    public void Process_LeavesTheGivenResponseAsItWas()
    {
        var header = new ResponseHeader { Name = "X-A", Value = "1" };

        new ResponsePipeline([Handler(x => x.Headers[0].Value = "2")]).Process(
            new GeneratedResponse(200, [header], "x"),
            Context(false)
        );

        Assert.AreEqual("1", header.Value);
    }

    [TestMethod]
    public void PlaceholderHandler_GivesEachRuleWhatTheLastOneLeft()
    {
        var draft = new ResponseDraft(
            new GeneratedResponse(200, [new ResponseHeader { Name = "X-A", Value = "1" }], "1"),
            Context(false)
        );

        new PlaceholderHandler([Replaces("1", "2"), Replaces("2", "3")]).Handle(draft);

        Assert.AreEqual(("3", "3"), (draft.Body, draft.Headers[0].Value));
    }

    [TestMethod]
    [DataRow(404, true, true)]
    [DataRow(404, false, false)]
    [DataRow(200, true, false)]
    public void NotFoundHandler_RefusalThatIsAllowed_BecomesThePageOfTheServer(
        int status,
        bool mayRefuse,
        bool isReplaced
    )
    {
        var draft = new ResponseDraft(new GeneratedResponse(status, [], "x"), Context(mayRefuse));

        new NotFoundHandler(Pages()).Handle(draft);

        Assert.AreEqual((isReplaced, isReplaced ? "the page" : "x"), (draft.IsComplete, draft.Body));
    }

    [TestMethod]
    [DataRow("/site.sqlite", true, true)]
    [DataRow("/site.sqlite", false, false)]
    [DataRow("/site.sql", true, false)]
    public void BinaryFileResponder_AnswersWithThePageOfTheServer(string target, bool mayRefuse, bool isAnswered)
    {
        var context = Context(mayRefuse, target);

        Assert.AreEqual(isAnswered ? Page : null, new BinaryFileResponder(Pages()).Respond(context));
    }

    private static INotFoundPages Pages()
    {
        var pages = new Mock<INotFoundPages>();
        pages.Setup(x => x.For("nginx", "shop.test", It.IsAny<string>())).Returns(Page);
        return pages.Object;
    }

    private static ResponseContext Context(bool mayRefuse, string target = "/x")
    {
        return new ResponseContext(
            new Entry { Host = "shop.test", Target = target },
            AnswerPolicy.For(new RequestProfile(ResponseKind.File, "a file", "nginx", mayRefuse), false, true)
        );
    }

    private static GeneratedResponse Process(params IResponseHandler[] handlers)
    {
        return new ResponsePipeline(handlers).Process(new GeneratedResponse(200, [], "x"), Context(false));
    }

    private static IResponseHandler Appends(string text)
    {
        return Handler(x => x.Body += text);
    }

    private static IResponseHandler Handler(Action<ResponseDraft> handle)
    {
        var handler = new Mock<IResponseHandler>();
        handler.Setup(x => x.Handle(It.IsAny<ResponseDraft>())).Callback(handle);
        return handler.Object;
    }

    private static IPlaceholderRule Replaces(string from, string to)
    {
        var rule = new Mock<IPlaceholderRule>();
        rule.Setup(x => x.Fill(It.IsAny<string>(), It.IsAny<FilledValues>()))
            .Returns((string text, FilledValues _) => text.Replace(from, to));
        return rule.Object;
    }
}
