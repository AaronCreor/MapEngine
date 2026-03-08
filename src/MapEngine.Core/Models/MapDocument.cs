namespace MapEngine.Core.Models;

public sealed class MapDocument
{
    public required string SourcePath { get; init; }

    public required double ViewBoxX { get; init; }

    public required double ViewBoxY { get; init; }

    public required double ViewBoxWidth { get; init; }

    public required double ViewBoxHeight { get; init; }

    public IReadOnlyList<MapRegionDefinition> Regions { get; init; } = [];
}
