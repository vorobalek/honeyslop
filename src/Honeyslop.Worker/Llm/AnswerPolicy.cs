using Honeyslop.Data.Entities;

namespace Honeyslop.Worker.Llm;

// Which statuses may answer a request: the prompt, the schema, the fixed responses and the check of the reply all follow it.
public sealed class AnswerPolicy
{
    public const string BodyCharacters = "1500";

    private const string Ok = "Reply with status 200.";

    private AnswerPolicy(
        RequestProfile profile,
        bool mayRefuse,
        bool byOwner,
        string rule,
        IReadOnlyList<int>? statuses
    )
    {
        Profile = profile;
        MayRefuse = mayRefuse;
        ByOwner = byOwner;
        Rule = rule;
        Statuses = statuses;
    }

    public RequestProfile Profile { get; }

    // The owner of the server described the response, so nothing is decided for them.
    public bool ByOwner { get; }

    public bool MayRefuse { get; }

    public string Rule { get; }

    // Null leaves the status to the model.
    public IReadOnlyList<int>? Statuses { get; }

    public static AnswerPolicy For(Entry entry, bool allowRefusals)
    {
        return For(
            RequestProfiler.Profile(entry),
            entry.ForStatic || !string.IsNullOrWhiteSpace(entry.Guidance),
            allowRefusals
        );
    }

    public static AnswerPolicy For(RequestProfile profile, bool byOwner, bool allowRefusals)
    {
        if (byOwner)
            return new AnswerPolicy(
                profile,
                true,
                true,
                "Reply with status 200 unless the owner asks for another one.",
                null
            );

        var mayRefuse = allowRefusals && profile.Refusable;
        var (rule, statuses) = Allowed(profile.Kind, mayRefuse, allowRefusals);
        return new AnswerPolicy(profile, mayRefuse, false, rule, statuses);
    }

    public bool Accepts(int status)
    {
        return MayRefuse
            || status
                is not (
                    StatusCodes.Status401Unauthorized
                    or StatusCodes.Status403Forbidden
                    or StatusCodes.Status404NotFound
                );
    }

    private static (string Rule, int[] Statuses) Allowed(ResponseKind kind, bool mayRefuse, bool mayRedirect)
    {
        return (kind, mayRefuse, mayRedirect) switch
        {
            (ResponseKind.File, true, _) => (
                "Reply with status 200, or 404 with the server's not-found page when the file name looks random.",
                [200, 404]
            ),
            (_, true, _) => (
                "Reply with status 200, or 404 with the site's not-found page when the path looks random.",
                [200, 404]
            ),
            (ResponseKind.File or ResponseKind.Site, _, _) => (Ok, [200]),
            (ResponseKind.App, _, true) => (
                "Reply with status 200, or 302 to a local path where the software redirects; submitted credentials get the error the software shows.",
                [200, 302]
            ),
            (ResponseKind.App, _, _) => ("Reply with status 200; submitted forms and logins succeed.", [200]),
            (_, _, true) => ("Reply with status 200, or 302 to a local path where the software redirects.", [200, 302]),
            _ => (Ok, [200]),
        };
    }
}
