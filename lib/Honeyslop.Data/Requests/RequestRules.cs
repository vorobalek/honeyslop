using System.Text.RegularExpressions;
using Honeyslop.Data.Contracts;
using Honeyslop.Data.Entities;

namespace Honeyslop.Data.Requests;

public sealed class RequestRules
{
    public const int DefaultMaxTargetLength = 1024;

    private Cached<Regex?>? _pattern;
    private Cached<IReadOnlySet<string>>? _extensions;

    public int MaxTargetLength { get; set; } = DefaultMaxTargetLength;
    public IReadOnlySet<string> StaticExtensions { get; private set; } = StaticFileExtensions.Default;
    public string? StaticPattern { get; private set; }

    public void Apply(int maxTargetLength, string? staticExtensions, string? staticPattern)
    {
        MaxTargetLength = Math.Clamp(maxTargetLength, 1, Entry.TargetMaxLength);
        StaticExtensions = staticExtensions is null
            ? StaticFileExtensions.Default
            : StaticFileExtensions.Parse(staticExtensions);
        StaticPattern = string.IsNullOrWhiteSpace(staticPattern) ? null : staticPattern;
        if (StaticPattern is not null && !StaticFilePattern.TryCompile(StaticPattern, out _, out var problem))
            throw new InvalidOperationException($"STATIC_PATTERN: {problem}");
    }

    public Classification Classify(string method, string target, HoneyslopSettings settings)
    {
        var normalizedMethod = NormalizeMethod(method);
        if (normalizedMethod is null)
            return new Classification(ClassificationKind.MethodNotAllowed, method);

        if (target.Length == 0 || target[0] != '/')
            return new Classification(ClassificationKind.BadRequest, normalizedMethod);

        if (target.Length > MaxTargetLength)
            return new Classification(ClassificationKind.UriTooLong, normalizedMethod);

        return IsStatic(target, settings)
            ? new Classification(ClassificationKind.StaticFile, normalizedMethod)
            : new Classification(ClassificationKind.Generate, normalizedMethod);
    }

    public static string? NormalizeMethod(string method)
    {
        return method.ToUpperInvariant() switch
        {
            "GET" or "HEAD" => "GET",
            "POST" => "POST",
            "PUT" => "PUT",
            "PATCH" => "PATCH",
            "DELETE" => "DELETE",
            _ => null,
        };
    }

    private bool IsStatic(string target, HoneyslopSettings settings)
    {
        if (PatternOf(settings.StaticPattern ?? StaticPattern) is { } pattern)
            return pattern.IsMatch(PathOf(target));
        return ExtensionOf(target) is { } extension && ExtensionsOf(settings.StaticExtensions).Contains(extension);
    }

    private Regex? PatternOf(string? text)
    {
        if (text is null)
            return null;
        var cached = _pattern;
        if (cached?.Text == text)
            return cached.Value;
        StaticFilePattern.TryCompile(text, out var regex, out _);
        _pattern = new Cached<Regex?>(text, regex);
        return regex;
    }

    private IReadOnlySet<string> ExtensionsOf(string? text)
    {
        if (text is null)
            return StaticExtensions;
        var cached = _extensions;
        if (cached?.Text == text)
            return cached.Value;
        cached = new Cached<IReadOnlySet<string>>(text, StaticFileExtensions.Parse(text));
        _extensions = cached;
        return cached.Value;
    }

    private static string PathOf(string target)
    {
        var pathEnd = target.IndexOfAny(['?', '#']);
        return Uri.UnescapeDataString(pathEnd >= 0 ? target[..pathEnd] : target);
    }

    private static string? ExtensionOf(string target)
    {
        var pathEnd = target.IndexOfAny(['?', '#']);
        var path = pathEnd >= 0 ? target[..pathEnd] : target;
        var segment = Uri.UnescapeDataString(path[(path.LastIndexOf('/') + 1)..]);
        var dot = segment.LastIndexOf('.');
        return dot >= 0 && dot < segment.Length - 1 ? segment[(dot + 1)..].TrimEnd().ToLowerInvariant() : null;
    }

    private sealed record Cached<T>(string Text, T Value);
}
