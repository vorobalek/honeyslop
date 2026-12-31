using Honeyslop.Admin.Core.Services;

namespace Honeyslop.Admin.Mcp.Records;

public sealed class GeneratorRecords(IGeneratorsService generatorsService) : ReadOnlyRecords
{
    internal const string Readable = "generators: model servers with their last 24 hours, and the queue";

    public override RecordKind Kind => RecordKind.Generators;
    public override string ReadReference => Readable;

    public override async Task<object> GetAsync(RecordQuery query, CancellationToken cancellationToken)
    {
        query.EnsureOnly();
        var overview = await generatorsService.GetOverviewAsync(cancellationToken);
        return new
        {
            overview.Configured,
            overview.Generators,
            overview.TotalSlots,
            overview.BusySlots,
            overview.Totals,
            overview.OldestQueuedAt,
            Generating = RecordTable.From(
                [.. overview.Generating.Select(EntryRecords.Row)],
                overview.Generating.Length
            ),
            Queued = RecordTable.From([.. overview.Queued.Select(EntryRecords.Row)], overview.Totals.Queued),
        };
    }
}
