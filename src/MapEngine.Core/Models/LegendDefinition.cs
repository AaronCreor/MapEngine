namespace MapEngine.Core.Models;

public sealed class LegendDefinition
{
    public string Title { get; set; } = "Legend";

    public LegendPlacement Placement { get; set; } = LegendPlacement.BottomLeft;

    public bool IsVisible { get; set; } = true;

    public List<LegendItem> Items { get; set; } = [];
}
