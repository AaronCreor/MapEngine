namespace MapEngine.Core.Models;

public sealed class CsvImportRequest
{
    public required string CsvPath { get; init; }

    public required string RegionColumn { get; init; }

    public CsvImportMode Mode { get; init; } = CsvImportMode.DirectColor;

    public string? ColorColumn { get; init; }

    public string? ValueColumn { get; init; }

    public string? LegendLabelColumn { get; init; }

    public string MinimumColorHex { get; init; } = "#F1E0B2";

    public string MaximumColorHex { get; init; } = "#8B1E3F";

    public int GeneratedLegendSteps { get; init; } = 5;

    public bool ReplaceLegend { get; init; } = true;
}
