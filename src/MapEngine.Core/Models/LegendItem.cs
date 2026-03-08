namespace MapEngine.Core.Models;

public sealed class LegendItem
{
    public string Id { get; set; } = Guid.NewGuid().ToString("N");

    public string Label { get; set; } = "Category";

    public string ColorHex { get; set; } = "#4F81BD";

    public string Description { get; set; } = string.Empty;
}
