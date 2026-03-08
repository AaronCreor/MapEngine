namespace MapEngine.Core.Models;

public sealed class MapProject
{
    public string ProjectName { get; set; } = "Untitled Project";

    public string BaseMapPath { get; set; } = string.Empty;

    public string? ProjectFilePath { get; set; }

    public DateTimeOffset CreatedUtc { get; set; } = DateTimeOffset.UtcNow;

    public DateTimeOffset ModifiedUtc { get; set; } = DateTimeOffset.UtcNow;

    public string BackgroundHex { get; set; } = "#F7F3ED";

    public string DefaultFillHex { get; set; } = "#ECECEC";

    public string DefaultStrokeHex { get; set; } = "#1F1F1F";

    public double DefaultStrokeThickness { get; set; } = 0.2;

    public LegendDefinition Legend { get; set; } = new();

    public Dictionary<string, RegionStyle> RegionStyles { get; set; } = new(StringComparer.OrdinalIgnoreCase);

    public MapProject Clone()
    {
        return new MapProject
        {
            ProjectName = ProjectName,
            BaseMapPath = BaseMapPath,
            ProjectFilePath = ProjectFilePath,
            CreatedUtc = CreatedUtc,
            ModifiedUtc = ModifiedUtc,
            BackgroundHex = BackgroundHex,
            DefaultFillHex = DefaultFillHex,
            DefaultStrokeHex = DefaultStrokeHex,
            DefaultStrokeThickness = DefaultStrokeThickness,
            Legend = new LegendDefinition
            {
                Title = Legend.Title,
                Placement = Legend.Placement,
                IsVisible = Legend.IsVisible,
                Items = Legend.Items.Select(
                    item => new LegendItem
                    {
                        Id = item.Id,
                        Label = item.Label,
                        ColorHex = item.ColorHex,
                        Description = item.Description
                    }).ToList()
            },
            RegionStyles = RegionStyles.ToDictionary(pair => pair.Key, pair => pair.Value.Clone(), StringComparer.OrdinalIgnoreCase)
        };
    }
}
