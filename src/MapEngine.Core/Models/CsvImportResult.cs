namespace MapEngine.Core.Models;

public sealed class CsvImportResult
{
    public Dictionary<string, RegionStyle> ImportedStyles { get; init; } = new(StringComparer.OrdinalIgnoreCase);

    public LegendDefinition? GeneratedLegend { get; init; }

    public int MatchedRegions { get; init; }

    public int UnmatchedRows { get; init; }

    public IReadOnlyList<string> UnmatchedRegionValues { get; init; } = [];
}
