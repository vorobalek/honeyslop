using Honeyslop.Data.Entities;
using Honeyslop.Data.Responses;

namespace Honeyslop.Worker.Responses;

// The response on its way through the handlers.
public sealed class ResponseDraft(GeneratedResponse response, ResponseContext context)
{
    public ResponseContext Context { get; } = context;

    public int Status { get; set; } = response.Status;

    public List<ResponseHeader> Headers { get; private set; } =
    [.. response.Headers.Select(x => new ResponseHeader { Name = x.Name, Value = x.Value })];

    public string Body { get; set; } = response.Body;

    // The one of the context, once the response has it.
    public string? Honeytoken { get; set; }

    // Set, no further handler runs.
    public bool IsComplete { get; private set; }

    public FilledValues Values { get; } =
        new(
            $"{context.Entry.Target}\n{context.Entry.RequestHeaders}\n{context.Entry.RequestBody}\n{context.Entry.Guidance}",
            context.Bait?.Value
        );

    public bool IsBodiless => Status is StatusCodes.Status204NoContent or StatusCodes.Status304NotModified;

    public bool IsHtml =>
        Header(ResponseHeaderRules.ContentType)?.Value.Contains("html", StringComparison.OrdinalIgnoreCase) ?? false;

    public ResponseHeader? Header(string name)
    {
        return Headers.Find(x => x.Name.Equals(name, StringComparison.OrdinalIgnoreCase));
    }

    public void SetHeader(string name, string value)
    {
        Headers.RemoveAll(x => x.Name.Equals(name, StringComparison.OrdinalIgnoreCase));
        Headers.Add(new ResponseHeader { Name = name, Value = value });
    }

    public void ReplaceHeaders(List<ResponseHeader> headers)
    {
        Headers = headers;
    }

    public bool Has(string value)
    {
        return Body.Contains(value, StringComparison.Ordinal)
            || Headers.Any(x => x.Value.Contains(value, StringComparison.Ordinal));
    }

    public void Complete(GeneratedResponse response)
    {
        Status = response.Status;
        Headers = [.. response.Headers];
        Body = response.Body;
        Honeytoken = response.Honeytoken;
        IsComplete = true;
    }

    public GeneratedResponse ToResponse()
    {
        return new GeneratedResponse(Status, Headers, Body, Honeytoken);
    }
}
