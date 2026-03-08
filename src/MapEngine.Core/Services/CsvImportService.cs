using System.Globalization;
using Microsoft.VisualBasic.FileIO;
using MapEngine.Core.Models;

namespace MapEngine.Core.Services;

public sealed class CsvImportService
{
    public IReadOnlyList<string> ReadHeaders(string csvPath)
    {
        using var parser = CreateParser(csvPath);
        return parser.EndOfData ? [] : parser.ReadFields() ?? [];
    }

    public CsvImportResult Import(MapDocument document, MapProject project, CsvImportRequest request)
    {
        ArgumentNullException.ThrowIfNull(document);
        ArgumentNullException.ThrowIfNull(project);
        ArgumentNullException.ThrowIfNull(request);

        var rows = ReadRows(request.CsvPath, out var headers);
        var regionIndex = GetHeaderIndex(headers, request.RegionColumn);

        var aliasLookup = BuildAliasLookup(document);
        var importedStyles = new Dictionary<string, RegionStyle>(StringComparer.OrdinalIgnoreCase);
        var unmatchedRegions = new List<string>();

        LegendDefinition? generatedLegend = null;

        switch (request.Mode)
        {
            case CsvImportMode.DirectColor:
                generatedLegend = ImportDirectColors(rows, headers, request, regionIndex, aliasLookup, importedStyles, unmatchedRegions, project);
                break;
            case CsvImportMode.NumericGradient:
                generatedLegend = ImportGradient(rows, headers, request, regionIndex, aliasLookup, importedStyles, unmatchedRegions, project);
                break;
            default:
                throw new InvalidOperationException($"Unsupported CSV import mode '{request.Mode}'.");
        }

        return new CsvImportResult
        {
            ImportedStyles = importedStyles,
            GeneratedLegend = generatedLegend,
            MatchedRegions = importedStyles.Count,
            UnmatchedRows = unmatchedRegions.Count,
            UnmatchedRegionValues = unmatchedRegions
        };
    }

    private static LegendDefinition? ImportDirectColors(
        IReadOnlyList<string[]> rows,
        IReadOnlyList<string> headers,
        CsvImportRequest request,
        int regionIndex,
        IReadOnlyDictionary<string, string> aliasLookup,
        IDictionary<string, RegionStyle> importedStyles,
        ICollection<string> unmatchedRegions,
        MapProject project)
    {
        var colorIndex = GetHeaderIndex(headers, request.ColorColumn, required: true);
        var legendIndex = GetHeaderIndex(headers, request.LegendLabelColumn, required: false);
        var legendMap = new Dictionary<string, LegendItem>(StringComparer.OrdinalIgnoreCase);

        foreach (var row in rows)
        {
            var regionValue = GetField(row, regionIndex);
            if (string.IsNullOrWhiteSpace(regionValue))
            {
                continue;
            }

            if (!TryResolveRegion(regionValue, aliasLookup, out var regionKey))
            {
                unmatchedRegions.Add(regionValue);
                continue;
            }

            var colorValue = GetField(row, colorIndex);
            if (!ColorScale.TryNormalizeHex(colorValue ?? string.Empty, out var normalizedHex))
            {
                continue;
            }

            var style = CloneOrDefault(project, regionKey);
            style.FillHex = normalizedHex;

            if (legendIndex >= 0)
            {
                var legendLabel = GetField(row, legendIndex)?.Trim();
                if (!string.IsNullOrWhiteSpace(legendLabel))
                {
                    if (!legendMap.TryGetValue(legendLabel, out var item))
                    {
                        item = new LegendItem
                        {
                            Label = legendLabel,
                            ColorHex = normalizedHex
                        };
                        legendMap.Add(legendLabel, item);
                    }

                    style.LegendItemId = item.Id;
                }
            }

            importedStyles[regionKey] = style;
        }

        if (legendMap.Count == 0 || !request.ReplaceLegend)
        {
            return null;
        }

        return new LegendDefinition
        {
            Title = "CSV Legend",
            Placement = project.Legend.Placement,
            IsVisible = true,
            Items = legendMap.Values.OrderBy(item => item.Label, StringComparer.OrdinalIgnoreCase).ToList()
        };
    }

    private static LegendDefinition? ImportGradient(
        IReadOnlyList<string[]> rows,
        IReadOnlyList<string> headers,
        CsvImportRequest request,
        int regionIndex,
        IReadOnlyDictionary<string, string> aliasLookup,
        IDictionary<string, RegionStyle> importedStyles,
        ICollection<string> unmatchedRegions,
        MapProject project)
    {
        var valueIndex = GetHeaderIndex(headers, request.ValueColumn, required: true);
        var values = new List<(string RegionKey, double Value)>();

        foreach (var row in rows)
        {
            var regionValue = GetField(row, regionIndex);
            if (string.IsNullOrWhiteSpace(regionValue))
            {
                continue;
            }

            if (!TryResolveRegion(regionValue, aliasLookup, out var regionKey))
            {
                unmatchedRegions.Add(regionValue);
                continue;
            }

            if (!double.TryParse(GetField(row, valueIndex), NumberStyles.Float, CultureInfo.InvariantCulture, out var value))
            {
                continue;
            }

            values.Add((regionKey, value));
        }

        if (values.Count == 0)
        {
            return null;
        }

        var minimum = values.Min(entry => entry.Value);
        var maximum = values.Max(entry => entry.Value);
        var range = Math.Abs(maximum - minimum) < double.Epsilon ? 1 : maximum - minimum;

        foreach (var entry in values)
        {
            var t = (entry.Value - minimum) / range;
            var style = CloneOrDefault(project, entry.RegionKey);
            style.FillHex = ColorScale.Interpolate(request.MinimumColorHex, request.MaximumColorHex, t);
            importedStyles[entry.RegionKey] = style;
        }

        if (!request.ReplaceLegend)
        {
            return null;
        }

        var steps = Math.Clamp(request.GeneratedLegendSteps, 2, 9);
        var legendItems = new List<LegendItem>(steps);
        for (var index = 0; index < steps; index++)
        {
            var start = minimum + ((range / steps) * index);
            var end = minimum + ((range / steps) * (index + 1));
            var midpoint = steps == 1 ? 0 : (double)index / (steps - 1);

            legendItems.Add(new LegendItem
            {
                Label = $"{ColorScale.FormatNumber(start)} - {ColorScale.FormatNumber(end)}",
                ColorHex = ColorScale.Interpolate(request.MinimumColorHex, request.MaximumColorHex, midpoint)
            });
        }

        return new LegendDefinition
        {
            Title = "Data Scale",
            Placement = project.Legend.Placement,
            IsVisible = true,
            Items = legendItems
        };
    }

    private static RegionStyle CloneOrDefault(MapProject project, string regionKey)
    {
        return project.RegionStyles.TryGetValue(regionKey, out var style)
            ? style.Clone()
            : new RegionStyle
            {
                FillHex = project.DefaultFillHex,
                StrokeHex = project.DefaultStrokeHex,
                StrokeThickness = project.DefaultStrokeThickness,
                Opacity = 1.0
            };
    }

    private static IReadOnlyDictionary<string, string> BuildAliasLookup(MapDocument document)
    {
        var lookup = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);

        foreach (var region in document.Regions)
        {
            lookup[region.Key] = region.Key;
            lookup[RegionIdentityResolver.NormalizeToken(region.DisplayName)] = region.Key;

            foreach (var alias in region.Aliases)
            {
                lookup[alias] = region.Key;
                lookup[RegionIdentityResolver.NormalizeToken(alias)] = region.Key;
            }
        }

        return lookup;
    }

    private static bool TryResolveRegion(string regionValue, IReadOnlyDictionary<string, string> aliasLookup, out string regionKey)
    {
        return aliasLookup.TryGetValue(regionValue.Trim(), out regionKey)
               || aliasLookup.TryGetValue(RegionIdentityResolver.NormalizeToken(regionValue), out regionKey);
    }

    private static List<string[]> ReadRows(string csvPath, out List<string> headers)
    {
        using var parser = CreateParser(csvPath);
        headers = (parser.ReadFields() ?? []).ToList();

        var rows = new List<string[]>();
        while (!parser.EndOfData)
        {
            rows.Add(parser.ReadFields() ?? []);
        }

        return rows;
    }

    private static TextFieldParser CreateParser(string csvPath)
    {
        if (!File.Exists(csvPath))
        {
            throw new FileNotFoundException("The CSV file could not be found.", csvPath);
        }

        var parser = new TextFieldParser(csvPath)
        {
            HasFieldsEnclosedInQuotes = true,
            TrimWhiteSpace = true
        };

        parser.SetDelimiters(",");
        return parser;
    }

    private static int GetHeaderIndex(IReadOnlyList<string> headers, string? columnName, bool required = true)
    {
        if (string.IsNullOrWhiteSpace(columnName))
        {
            if (required)
            {
                throw new InvalidOperationException("A required CSV column was not provided.");
            }

            return -1;
        }

        for (var index = 0; index < headers.Count; index++)
        {
            if (headers[index].Equals(columnName, StringComparison.OrdinalIgnoreCase))
            {
                return index;
            }
        }

        if (required)
        {
            throw new InvalidOperationException($"The CSV column '{columnName}' was not found.");
        }

        return -1;
    }

    private static string? GetField(IReadOnlyList<string> row, int index)
    {
        return index >= 0 && index < row.Count ? row[index] : null;
    }
}
