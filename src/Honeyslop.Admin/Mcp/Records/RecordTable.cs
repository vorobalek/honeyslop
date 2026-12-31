using System.Globalization;
using Honeyslop.Admin.Core.Contracts;
using Honeyslop.Data.Enums;

namespace Honeyslop.Admin.Mcp.Records;

// A list as column names once and a row of values per record: naming every field in every record takes several times more.
internal sealed record RecordTable(int Total, string[] Columns, object?[][] Rows, string? More)
{
    // Columns no row has a value for. Left out without a word they read as unknown.
    public string[]? Empty { get; init; }

    // Asked for but left as they were: expired since, replaced or never there.
    public long[]? Skipped { get; init; }

    // Asked for by id and not there.
    public string[]? Unknown { get; init; }

    public static async Task<RecordTable> FromAsync(
        string[] ids,
        Func<string, Task<IReadOnlyDictionary<string, object?>?>> find
    )
    {
        var rows = new List<IReadOnlyDictionary<string, object?>>();
        var unknown = new List<string>();
        foreach (var id in ids)
            if (await find(id) is { } row)
                rows.Add(row);
            else
                unknown.Add(id);
        return From([.. rows], rows.Count) with { Unknown = unknown.Count > 0 ? [.. unknown] : null };
    }

    public static RecordTable From<T>(PagedDto<T> page, Func<T, IReadOnlyDictionary<string, object?>> row)
    {
        var more = page.Page + 1 < page.PageCount ? $"page {page.Page + 1} of 0-{page.PageCount - 1} is next" : null;
        return From([.. page.Items.Select(row)], page.Total, more);
    }

    public static RecordTable From(IReadOnlyDictionary<string, object?>[] rows, int total, string? more = null)
    {
        var columns = rows.SelectMany(x => x.Where(y => y.Value is not null).Select(y => y.Key)).ToHashSet();
        string[] ordered = [.. rows.SelectMany(x => x.Keys).Distinct().Where(columns.Contains)];
        string[] empty = [.. rows.SelectMany(x => x.Keys).Distinct().Except(ordered)];
        return new RecordTable(
            total,
            ordered,
            [.. rows.Select(x => ordered.Select(y => x.GetValueOrDefault(y)).ToArray())],
            more
        )
        {
            Empty = empty.Length > 0 ? empty : null,
        };
    }

    public static string? Time(DateTimeOffset? time)
    {
        return time?.UtcDateTime.ToString("yyyy-MM-ddTHH:mm:ssZ", CultureInfo.InvariantCulture);
    }

    public static Sorting<TColumn>? Sort<TColumn>(string? sort, IReadOnlyDictionary<string, TColumn> columns)
        where TColumn : struct, Enum
    {
        if (string.IsNullOrWhiteSpace(sort))
            return null;
        var name = sort.TrimStart('-');
        return columns.TryGetValue(name, out var column)
            ? new Sorting<TColumn>(column, sort.StartsWith('-') ? SortDirection.Desc : SortDirection.Asc)
            : throw new MalformedCallException($"sort is one of {string.Join(", ", columns.Keys)}.");
    }
}
