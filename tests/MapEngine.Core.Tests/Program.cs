using MapEngine.Core.Models;
using MapEngine.Core.Services;

var failures = new List<string>();

Run("loader groups multi-path regions", TestLoaderGroupsMultiPathRegions);
Run("csv import matches names and generates legend", TestCsvImportGeneratesLegend);
Run("svg export injects region styles and legend", TestSvgExportWritesStyledSvg);

if (failures.Count > 0)
{
    Console.Error.WriteLine("Regression harness failed:");
    foreach (var failure in failures)
    {
        Console.Error.WriteLine($"- {failure}");
    }

    return 1;
}

Console.WriteLine("All regression checks passed.");
return 0;

void Run(string name, Action test)
{
    try
    {
        test();
        Console.WriteLine($"PASS {name}");
    }
    catch (Exception exception)
    {
        failures.Add($"{name}: {exception.Message}");
    }
}

void TestLoaderGroupsMultiPathRegions()
{
    const string svg = """
                       <svg xmlns="http://www.w3.org/2000/svg" viewBox="0 0 100 50">
                         <path class="Angola" d="M0 0 L10 0 L10 10 Z" />
                         <path class="Angola" d="M12 0 L20 0 L20 8 Z" />
                         <path id="FR" name="France" d="M30 0 L40 0 L40 10 Z" />
                       </svg>
                       """;

    var tempSvg = WriteTempFile(".svg", svg);
    var loader = new SvgMapDocumentLoader();
    var document = loader.Load(tempSvg);

    var angola = document.Regions.Single(region => region.DisplayName == "Angola");
    Assert(angola.Geometries.Count == 2, "Expected Angola to contain two geometry parts.");
    Assert(document.Regions.Any(region => region.Key == "FR"), "Expected France to keep its ISO-like key.");
}

void TestCsvImportGeneratesLegend()
{
    const string svg = """
                       <svg xmlns="http://www.w3.org/2000/svg" viewBox="0 0 100 50">
                         <path id="FR" name="France" d="M30 0 L40 0 L40 10 Z" />
                         <path id="DE" name="Germany" d="M42 0 L52 0 L52 10 Z" />
                       </svg>
                       """;

    const string csv = """
                       country,color,status
                       France,#ff0000,Allowed
                       DE,#00ff00,Prohibited
                       """;

    var tempSvg = WriteTempFile(".svg", svg);
    var tempCsv = WriteTempFile(".csv", csv);
    var loader = new SvgMapDocumentLoader();
    var document = loader.Load(tempSvg);
    var project = new MapProject { BaseMapPath = tempSvg };

    var service = new CsvImportService();
    var result = service.Import(
        document,
        project,
        new CsvImportRequest
        {
            CsvPath = tempCsv,
            RegionColumn = "country",
            Mode = CsvImportMode.DirectColor,
            ColorColumn = "color",
            LegendLabelColumn = "status",
            ReplaceLegend = true
        });

    Assert(result.MatchedRegions == 2, "Expected two matched CSV regions.");
    Assert(result.GeneratedLegend is not null && result.GeneratedLegend.Items.Count == 2, "Expected legend categories to be generated.");
    Assert(result.ImportedStyles["FR"].FillHex == "#FF0000", "Expected France fill color to normalize to uppercase hex.");
}

void TestSvgExportWritesStyledSvg()
{
    const string svg = """
                       <svg xmlns="http://www.w3.org/2000/svg" viewBox="0 0 100 50">
                         <path id="FR" name="France" d="M30 0 L40 0 L40 10 Z" />
                       </svg>
                       """;

    var tempSvg = WriteTempFile(".svg", svg);
    var outputSvg = Path.Combine(Path.GetTempPath(), $"mapengine-export-{Guid.NewGuid():N}.svg");

    var loader = new SvgMapDocumentLoader();
    var document = loader.Load(tempSvg);
    var project = new MapProject
    {
        BaseMapPath = tempSvg,
        Legend = new LegendDefinition
        {
            Title = "Policy",
            Placement = LegendPlacement.TopRight,
            IsVisible = true,
            Items =
            [
                new LegendItem { Label = "Allowed", ColorHex = "#FF0000" }
            ]
        }
    };

    project.RegionStyles["FR"] = new RegionStyle
    {
        FillHex = "#112233",
        StrokeHex = "#445566",
        StrokeThickness = 0.8,
        Opacity = 0.7
    };

    var exporter = new SvgExportService();
    exporter.Export(document, project, outputSvg);

    var exported = File.ReadAllText(outputSvg);
    Assert(exported.Contains("fill=\"#112233\"", StringComparison.OrdinalIgnoreCase), "Expected exported SVG to contain the applied fill color.");
    Assert(exported.Contains("data-mapengine-generated=\"legend\"", StringComparison.OrdinalIgnoreCase), "Expected exported SVG to contain the generated legend group.");
}

static string WriteTempFile(string extension, string contents)
{
    var path = Path.Combine(Path.GetTempPath(), $"mapengine-test-{Guid.NewGuid():N}{extension}");
    File.WriteAllText(path, contents);
    return path;
}

static void Assert(bool condition, string message)
{
    if (!condition)
    {
        throw new InvalidOperationException(message);
    }
}
