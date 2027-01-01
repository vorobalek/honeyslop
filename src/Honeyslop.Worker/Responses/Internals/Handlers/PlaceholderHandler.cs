namespace Honeyslop.Worker.Responses.Internals.Handlers;

internal sealed class PlaceholderHandler(IEnumerable<IPlaceholderRule> rules) : IResponseHandler
{
    private readonly IPlaceholderRule[] _rules = [.. rules];

    public void Handle(ResponseDraft draft)
    {
        foreach (var header in draft.Headers)
            header.Value = Fill(header.Value, draft.Values);
        draft.Body = Fill(draft.Body, draft.Values);
    }

    private string Fill(string text, FilledValues values)
    {
        return _rules.Aggregate(text, (current, rule) => rule.Fill(current, values));
    }
}
