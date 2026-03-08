namespace MapEngine.Core.Models;

public sealed class RegionStyle
{
    public string FillHex { get; set; } = "#ECECEC";

    public string StrokeHex { get; set; } = "#1F1F1F";

    public double StrokeThickness { get; set; } = 0.2;

    public double Opacity { get; set; } = 1.0;

    public string? LegendItemId { get; set; }

    public string? Note { get; set; }

    public RegionStyle Clone()
    {
        return new RegionStyle
        {
            FillHex = FillHex,
            StrokeHex = StrokeHex,
            StrokeThickness = StrokeThickness,
            Opacity = Opacity,
            LegendItemId = LegendItemId,
            Note = Note
        };
    }
}
