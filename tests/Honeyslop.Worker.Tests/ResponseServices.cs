using Honeyslop.Data.Entities;
using Honeyslop.Worker.Generation;
using Honeyslop.Worker.Honeytokens;
using Honeyslop.Worker.Llm;
using Honeyslop.Worker.Profiling;
using Honeyslop.Worker.Responses;
using Microsoft.Extensions.DependencyInjection;

namespace Honeyslop.Worker.Tests;

// The services as the worker registers them, for tests of what they do together.
internal static class ResponseServices
{
    private static readonly ServiceProvider Services = new ServiceCollection()
        .AddSingleton(TimeProvider.System)
        .AddResponseGeneration()
        .BuildServiceProvider();

    public static T[] All<T>()
    {
        return [.. Services.GetServices<T>()];
    }

    public static RequestProfile Profile(Entry entry)
    {
        return Services.GetRequiredService<IRequestProfiler>().Profile(entry);
    }

    public static RequestProfile Profile(string host, string target, string? body)
    {
        return Profile(
            new Entry
            {
                Host = host,
                Target = target,
                RequestBody = body,
            }
        );
    }

    public static GeneratedResponse Process(
        GeneratedResponse response,
        Entry entry,
        AnswerPolicy policy,
        Bait? bait = null
    )
    {
        return Services
            .GetRequiredService<IResponsePipeline>()
            .Process(response, new ResponseContext(entry, policy, bait));
    }

    public static GeneratedResponse? Respond(string host, string target, AnswerPolicy policy)
    {
        var context = new ResponseContext(new Entry { Host = host, Target = target }, policy);
        return All<IResponder>().Select(x => x.Respond(context)).FirstOrDefault(x => x is not null);
    }
}
