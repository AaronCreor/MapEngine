namespace MapEngine.Core.Models;

public sealed class MapRegionDefinition
{
    public required string Key { get; init; }

    public required string DisplayName { get; init; }

    public string? IsoCode { get; init; }

    public IReadOnlyList<string> Aliases { get; init; } = [];

    public IReadOnlyList<MapRegionGeometry> Geometries { get; init; } = [];
}
