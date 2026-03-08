using System.Globalization;
using System.Xml.Linq;
using MapEngine.Core.Models;

namespace MapEngine.Core.Services;

public sealed class SvgExportService
{
    public void Export(MapDocument document, MapProject project, string targetSvgPath)
    {
        ArgumentNullException.ThrowIfNull(document);
        ArgumentNullException.ThrowIfNull(project);

        if (!File.Exists(project.BaseMapPath))
        {
            throw new FileNotFoundException("The base SVG referenced by the project could not be found.", project.BaseMapPath);
        }

        var xml = XDocument.Load(project.BaseMapPath, LoadOptions.PreserveWhitespace);
        var svg = xml.Root ?? throw new InvalidOperationException("The base SVG is missing a root element.");
        var svgNamespace = svg.Name.Namespace;

        svg.SetAttributeValue("fill", project.DefaultFillHex);
        svg.SetAttributeValue("stroke", project.DefaultStrokeHex);
        svg.SetAttributeValue("stroke-width", project.DefaultStrokeThickness.ToString("0.###", CultureInfo.InvariantCulture));

        foreach (var path in svg.Descendants().Where(element => element.Name.LocalName.Equals("path", StringComparison.OrdinalIgnoreCase)))
        {
            var identity = RegionIdentityResolver.Resolve(path);
            if (project.RegionStyles.TryGetValue(identity.Key, out var style))
            {
                ApplyStyle(path, style);
            }
        }

        foreach (var generated in svg.Descendants().Where(element =>
                     element.Attributes().Any(attribute =>
                         attribute.Name.LocalName.Equals("data-mapengine-generated", StringComparison.OrdinalIgnoreCase))))
        {
            generated.Remove();
        }

        if (project.Legend.IsVisible && project.Legend.Items.Count > 0)
        {
            svg.Add(BuildLegend(svgNamespace, document, project.Legend));
        }

        Directory.CreateDirectory(Path.GetDirectoryName(Path.GetFullPath(targetSvgPath)) ?? AppContext.BaseDirectory);
        xml.Save(targetSvgPath);
    }

    private static void ApplyStyle(XElement element, RegionStyle style)
    {
        element.SetAttributeValue("fill", ColorScale.NormalizeHex(style.FillHex));
        element.SetAttributeValue("stroke", ColorScale.NormalizeHex(style.StrokeHex));
        element.SetAttributeValue("stroke-width", style.StrokeThickness.ToString("0.###", CultureInfo.InvariantCulture));
        element.SetAttributeValue("opacity", Math.Clamp(style.Opacity, 0, 1).ToString("0.###", CultureInfo.InvariantCulture));
    }

    private static XElement BuildLegend(XNamespace svgNamespace, MapDocument document, LegendDefinition legend)
    {
        const double margin = 36;
        const double rowHeight = 34;
        const double swatchSize = 20;
        const double titleHeight = 32;
        const double legendWidth = 280;

        var legendHeight = 28 + titleHeight + (legend.Items.Count * rowHeight);
        var x = legend.Placement is LegendPlacement.TopLeft or LegendPlacement.BottomLeft
            ? document.ViewBoxX + margin
            : document.ViewBoxX + document.ViewBoxWidth - margin - legendWidth;
        var y = legend.Placement is LegendPlacement.TopLeft or LegendPlacement.TopRight
            ? document.ViewBoxY + margin
            : document.ViewBoxY + document.ViewBoxHeight - margin - legendHeight;

        var group = new XElement(svgNamespace + "g");
        group.SetAttributeValue("data-mapengine-generated", "legend");

        group.Add(
            new XElement(svgNamespace + "rect",
                new XAttribute("x", x.ToString("0.###", CultureInfo.InvariantCulture)),
                new XAttribute("y", y.ToString("0.###", CultureInfo.InvariantCulture)),
                new XAttribute("width", legendWidth.ToString("0.###", CultureInfo.InvariantCulture)),
                new XAttribute("height", legendHeight.ToString("0.###", CultureInfo.InvariantCulture)),
                new XAttribute("rx", "10"),
                new XAttribute("fill", "#FFFFFE"),
                new XAttribute("fill-opacity", "0.92"),
                new XAttribute("stroke", "#2B2B2B"),
                new XAttribute("stroke-width", "1.4")));

        group.Add(
            new XElement(svgNamespace + "text",
                new XAttribute("x", (x + 18).ToString("0.###", CultureInfo.InvariantCulture)),
                new XAttribute("y", (y + 28).ToString("0.###", CultureInfo.InvariantCulture)),
                new XAttribute("font-size", "24"),
                new XAttribute("font-weight", "700"),
                new XAttribute("font-family", "Segoe UI, Arial, sans-serif"),
                new XAttribute("fill", "#1F1F1F"),
                legend.Title));

        for (var index = 0; index < legend.Items.Count; index++)
        {
            var item = legend.Items[index];
            var rowY = y + titleHeight + 18 + (index * rowHeight);

            group.Add(
                new XElement(svgNamespace + "rect",
                    new XAttribute("x", (x + 18).ToString("0.###", CultureInfo.InvariantCulture)),
                    new XAttribute("y", (rowY - 14).ToString("0.###", CultureInfo.InvariantCulture)),
                    new XAttribute("width", swatchSize.ToString("0.###", CultureInfo.InvariantCulture)),
                    new XAttribute("height", swatchSize.ToString("0.###", CultureInfo.InvariantCulture)),
                    new XAttribute("fill", ColorScale.NormalizeHex(item.ColorHex)),
                    new XAttribute("stroke", "#1F1F1F"),
                    new XAttribute("stroke-width", "0.8")));

            group.Add(
                new XElement(svgNamespace + "text",
                    new XAttribute("x", (x + 48).ToString("0.###", CultureInfo.InvariantCulture)),
                    new XAttribute("y", rowY.ToString("0.###", CultureInfo.InvariantCulture)),
                    new XAttribute("font-size", "18"),
                    new XAttribute("font-family", "Segoe UI, Arial, sans-serif"),
                    new XAttribute("fill", "#1F1F1F"),
                    item.Label));
        }

        return group;
    }
}
