using System.Globalization;
using System.Xml.Linq;
using MapEngine.Core.Models;

namespace MapEngine.Core.Services;

public sealed class SvgMapDocumentLoader
{
    public MapDocument Load(string svgPath)
    {
        if (string.IsNullOrWhiteSpace(svgPath))
        {
            throw new ArgumentException("An SVG path is required.", nameof(svgPath));
        }

        if (!File.Exists(svgPath))
        {
            throw new FileNotFoundException("The SVG file could not be found.", svgPath);
        }

        var document = XDocument.Load(svgPath, LoadOptions.PreserveWhitespace);
        var svg = document.Root ?? throw new InvalidOperationException("The SVG document has no root element.");
        var viewBox = ParseViewBox(svg);

        var regions = new Dictionary<string, MutableRegion>(StringComparer.OrdinalIgnoreCase);
        var sourceOrder = 0;

        foreach (var path in svg.Descendants().Where(element => element.Name.LocalName.Equals("path", StringComparison.OrdinalIgnoreCase)))
        {
            var pathData = path.Attributes()
                .FirstOrDefault(attribute => attribute.Name.LocalName.Equals("d", StringComparison.OrdinalIgnoreCase))
                ?.Value;

            if (string.IsNullOrWhiteSpace(pathData))
            {
                continue;
            }

            var identity = RegionIdentityResolver.Resolve(path);
            if (!regions.TryGetValue(identity.Key, out var region))
            {
                region = new MutableRegion(identity.Key, identity.DisplayName, identity.IsoCode);
                regions.Add(identity.Key, region);
            }

            region.DisplayName = ChooseDisplayName(region.DisplayName, identity.DisplayName);
            region.IsoCode ??= identity.IsoCode;

            foreach (var alias in identity.Aliases)
            {
                region.Aliases.Add(alias);
            }

            region.Geometries.Add(new MapRegionGeometry
            {
                PathData = pathData.Trim(),
                SourceOrder = sourceOrder++
            });
        }

        return new MapDocument
        {
            SourcePath = Path.GetFullPath(svgPath),
            ViewBoxX = viewBox.x,
            ViewBoxY = viewBox.y,
            ViewBoxWidth = viewBox.width,
            ViewBoxHeight = viewBox.height,
            Regions = regions.Values
                .OrderBy(region => region.DisplayName, StringComparer.OrdinalIgnoreCase)
                .Select(region => new MapRegionDefinition
                {
                    Key = region.Key,
                    DisplayName = region.DisplayName,
                    IsoCode = region.IsoCode,
                    Aliases = region.Aliases.OrderBy(alias => alias, StringComparer.OrdinalIgnoreCase).ToList(),
                    Geometries = region.Geometries.OrderBy(geometry => geometry.SourceOrder).ToList()
                })
                .ToList()
        };
    }

    private static (double x, double y, double width, double height) ParseViewBox(XElement svg)
    {
        var viewBoxAttribute = svg.Attributes()
            .FirstOrDefault(attribute => attribute.Name.LocalName.Equals("viewBox", StringComparison.OrdinalIgnoreCase));

        if (viewBoxAttribute is null)
        {
            throw new InvalidOperationException("The SVG is missing a viewBox attribute.");
        }

        var parts = viewBoxAttribute.Value.Split([' ', ','], StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);
        if (parts.Length != 4)
        {
            throw new InvalidOperationException("The SVG viewBox attribute is invalid.");
        }

        return (
            ParseDouble(parts[0]),
            ParseDouble(parts[1]),
            ParseDouble(parts[2]),
            ParseDouble(parts[3]));
    }

    private static double ParseDouble(string value)
    {
        return double.Parse(value, NumberStyles.Float, CultureInfo.InvariantCulture);
    }

    private static string ChooseDisplayName(string current, string candidate)
    {
        return string.IsNullOrWhiteSpace(current) || candidate.Length > current.Length ? candidate : current;
    }

    private sealed class MutableRegion(string key, string displayName, string? isoCode)
    {
        public string Key { get; } = key;

        public string DisplayName { get; set; } = displayName;

        public string? IsoCode { get; set; } = isoCode;

        public HashSet<string> Aliases { get; } = new(StringComparer.OrdinalIgnoreCase);

        public List<MapRegionGeometry> Geometries { get; } = [];
    }
}
