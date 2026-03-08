# MapEngine

MapEngine is a Windows desktop prototype for building world map diagrams from a vector base map. The current implementation is a WPF application backed by a reusable C# core library so future work like subdivisions, richer analytics, alternate renderers, and more export targets can be added without rewriting the editor.

## Current capabilities

- Load the bundled `world.svg` and normalize SVG regions into a stable catalog.
- Click countries on the map or select them from the region list.
- Paint regions manually with fill, stroke, opacity, notes, and legend assignment.
- Create and edit legend items and place the legend in any map corner.
- Import CSV data by direct color mapping or numeric gradient mapping.
- Save and reopen projects as `.mapengine.json`.
- Export the styled map as `.svg` and `.png`.

## Solution structure

- `src/MapEngine.Core`
  - Domain models for projects, legends, regions, and import requests.
  - `SvgMapDocumentLoader` parses the base SVG into grouped map regions.
  - `CsvImportService` maps CSV rows onto regions by code, name, or alias.
  - `ProjectFileService` persists project files with path resolution.
  - `SvgExportService` writes a styled SVG and generated legend group.
- `src/MapEngine.App`
  - WPF desktop shell.
  - Native vector map surface in `Controls/MapCanvasView`.
  - CSV import configuration dialog.
- `tests/MapEngine.Core.Tests`
  - No-package regression harness for loader/import/export checks.

## Build and run from source

```powershell
dotnet build MapEngine.sln
dotnet run --project src/MapEngine.App/MapEngine.App.csproj
dotnet run --project tests/MapEngine.Core.Tests/MapEngine.Core.Tests.csproj
```

The desktop executable is also produced at:

```powershell
src/MapEngine.App/bin/Debug/net9.0-windows/MapEngine.App.exe
```

## Build a portable release locally

This publishes a self-contained Windows x64 folder that can be zipped and shipped without requiring a separate .NET install:

```powershell
dotnet publish src/MapEngine.App/MapEngine.App.csproj `
  -c Release `
  -r win-x64 `
  --self-contained true `
  -o publish/MapEngine-win-x64
```

## GitHub Actions artifact

The workflow in `.github/workflows/build-portable.yml`:

- restores and builds the solution on `windows-latest`
- runs the regression harness
- publishes a self-contained `win-x64` build
- uploads a zipped artifact named `MapEngine-win-x64-portable`

## Using the application

### Create or open a project

1. Launch the app.
2. Use `New Project` to start from the bundled `world.svg`.
3. Use `Open Project` to reopen a `.mapengine.json` file.
4. Use `Save` or `Save As` to persist your map state.

### Manually color regions

1. Click a country on the map or select it from the `Regions` list.
2. In `Selected Region`, set:
   - `Fill`
   - `Stroke`
   - `Stroke width`
   - `Opacity`
   - optional `Note`
3. Click `Apply Region`.
4. Use `Reset Region` to remove that country’s override and fall back to project defaults.

### Configure project-wide defaults

Use the `Project` section to set:

- project name
- map background color
- default fill color
- default stroke color

Then click `Apply Project Settings`.

### Work with legends

1. In the `Legend` section, choose whether the legend is shown.
2. Set the legend `Title` and `Placement`.
3. Add legend items with a label, color, and optional description.
4. Click `Apply Legend Settings`.
5. For any selected region, assign a legend item from `Legend item`.
6. `Use Legend Color` copies the selected legend color into the region fill before applying the region.

### Import CSV data

MapEngine currently supports two CSV import modes:

- `DirectColor`
  - You provide a region column and a color column.
  - Optional legend/category labels can also be imported.
- `NumericGradient`
  - You provide a region column and a numeric value column.
  - MapEngine generates colors between a minimum and maximum color and can generate a legend scale automatically.

#### Simplest numeric CSV

If your CSV looks like this:

```csv
country,value
France,67.4
Germany,83.2
Brazil,216.4
```

you can import it by:

1. Clicking `Import CSV`.
2. Setting `Region column` to `country`.
3. Setting `Import mode` to `NumericGradient`.
4. Setting `Numeric value column` to `value`.
5. Choosing the minimum and maximum colors for the gradient.
6. Clicking `Import`.

That will assign the numeric values to matching countries and color them on a generated gradient.

#### Direct color CSV example

```csv
country,color,status
Japan,#2E8B57,No death penalty
United States,#C0392B,Allowed
Brazil,#F4D03F,Legal but not practiced
```

Import this by:

1. Clicking `Import CSV`.
2. Setting `Region column` to `country`.
3. Choosing `DirectColor`.
4. Setting `Color column` to `color`.
5. Optionally setting `Legend label column` to `status`.
6. Clicking `Import`.

#### Matching behavior

The importer is more flexible than a strict “first column country, second column value” rule. It tries to match regions by:

- ISO-like codes such as `FR` or `DE`
- normalized country names such as `France`
- aliases derived from the source SVG identifiers

### Exporting

- `Export SVG` writes a styled SVG with the current legend embedded into the output.
- `Export PNG` renders the current map view to a PNG image.

## Notes for next iterations

- Add subdivision-aware map documents behind the same `MapDocument` abstraction.
- Introduce project-level color palettes and reusable thematic presets.
- Extend export services with PDF or print-focused output.
- Add undo/redo and batch editing across selected region sets.
