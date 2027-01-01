namespace Honeyslop.Worker.Responses;

// Small models write values they know by heart whatever the prompt says, so code puts random ones of the same form in their place.
// Each rule knows one sort of value. They run in the order of their registration.
public interface IPlaceholderRule
{
    string Fill(string text, FilledValues values);
}
