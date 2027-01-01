namespace Honeyslop.Worker.Responses.Internals.PlaceholderRules;

internal sealed class NumberRule : IPlaceholderRule
{
    public string Fill(string text, FilledValues values)
    {
        return KnownSequence.NumberRegex().Replace(text, x => values.Once(x.Value, RandomText.SameForm));
    }
}
