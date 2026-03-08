using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using Microsoft.Win32;
using MapEngine.App.Dialogs;
using MapEngine.Core.Models;
using MapEngine.Core.Services;
using Forms = System.Windows.Forms;

namespace MapEngine.App;

public partial class MainWindow : Window
{
    private readonly SvgMapDocumentLoader _documentLoader = new();
    private readonly ProjectFileService _projectFileService = new();
    private readonly SvgExportService _svgExportService = new();
    private readonly CsvImportService _csvImportService = new();

    private MapDocument? _document;
    private MapProject? _project;
    private List<MapRegionDefinition> _allRegions = [];
    private TextBox? _activeColorTextBox;
    private bool _isDirty;
    private bool _suppressUiUpdates;

    public MainWindow()
    {
        InitializeComponent();

        LegendPlacementComboBox.ItemsSource = Enum.GetValues<LegendPlacement>();
        MapCanvasView.RegionSelected += MapCanvasView_OnRegionSelected;

        Loaded += OnLoaded;
    }

    private void OnLoaded(object sender, RoutedEventArgs e)
    {
        try
        {
            CreateNewProject();
        }
        catch (Exception exception)
        {
            System.Windows.MessageBox.Show(this, exception.Message, "MapEngine", MessageBoxButton.OK, MessageBoxImage.Error);
        }
    }

    private void CreateNewProject()
    {
        var baseMapPath = GetBundledWorldMapPath();
        _document = _documentLoader.Load(baseMapPath);
        _project = new MapProject
        {
            ProjectName = "Untitled Project",
            BaseMapPath = baseMapPath,
            Legend = new LegendDefinition
            {
                Title = "Legend",
                Placement = LegendPlacement.BottomLeft,
                IsVisible = true
            }
        };

        _allRegions = _document.Regions.ToList();
        _isDirty = false;

        LoadProjectIntoUi();
        SetStatus("Created a new project.");
    }

    private void LoadProject(string projectPath)
    {
        _project = _projectFileService.Load(projectPath);
        _document = _documentLoader.Load(_project.BaseMapPath);
        _allRegions = _document.Regions.ToList();
        _isDirty = false;

        LoadProjectIntoUi();
        SetStatus($"Opened project '{_project.ProjectName}'.");
    }

    private void LoadProjectIntoUi()
    {
        if (_project is null || _document is null)
        {
            return;
        }

        _suppressUiUpdates = true;

        ProjectNameTextBox.Text = _project.ProjectName;
        BackgroundHexTextBox.Text = _project.BackgroundHex;
        DefaultFillTextBox.Text = _project.DefaultFillHex;
        DefaultStrokeTextBox.Text = _project.DefaultStrokeHex;

        LegendVisibleCheckBox.IsChecked = _project.Legend.IsVisible;
        LegendTitleTextBox.Text = _project.Legend.Title;
        LegendPlacementComboBox.SelectedItem = _project.Legend.Placement;

        RefreshLegendBindings();
        RefreshRegionList();

        MapCanvasView.Load(_document, _project, GetSelectedRegionKey());

        _suppressUiUpdates = false;
        UpdateWindowTitle();
        SetActiveColorTarget(DefaultFillTextBox, "Default fill");
    }

    private void RefreshRegionList()
    {
        var search = RegionSearchTextBox.Text?.Trim() ?? string.Empty;
        var filtered = string.IsNullOrWhiteSpace(search)
            ? _allRegions
            : _allRegions
                .Where(region =>
                    region.DisplayName.Contains(search, StringComparison.OrdinalIgnoreCase) ||
                    region.Key.Contains(search, StringComparison.OrdinalIgnoreCase) ||
                    region.Aliases.Any(alias => alias.Contains(search, StringComparison.OrdinalIgnoreCase)))
                .ToList();

        var selectedKey = GetSelectedRegionKey();
        RegionsListBox.ItemsSource = filtered;
        RegionsListBox.SelectedItem = filtered.FirstOrDefault(region => region.Key.Equals(selectedKey, StringComparison.OrdinalIgnoreCase));
    }

    private void RefreshLegendBindings()
    {
        if (_project is null)
        {
            return;
        }

        LegendItemsListBox.ItemsSource = null;
        LegendItemsListBox.ItemsSource = _project.Legend.Items;

        RegionLegendComboBox.ItemsSource = null;
        RegionLegendComboBox.ItemsSource = _project.Legend.Items;
        RegionLegendComboBox.SelectedItem = null;
    }

    private void LoadSelectedRegionEditor(MapRegionDefinition? region)
    {
        if (_project is null)
        {
            return;
        }

        SelectedRegionNameTextBlock.Text = region?.DisplayName ?? "No region selected";
        if (region is null)
        {
            RegionFillTextBox.Text = _project.DefaultFillHex;
            RegionStrokeTextBox.Text = _project.DefaultStrokeHex;
            RegionStrokeWidthTextBox.Text = _project.DefaultStrokeThickness.ToString("0.###", CultureInfo.InvariantCulture);
            RegionOpacityTextBox.Text = "1.0";
            RegionNoteTextBox.Text = string.Empty;
            RegionLegendComboBox.SelectedItem = null;
            return;
        }

        var style = _project.RegionStyles.TryGetValue(region.Key, out var regionStyle)
            ? regionStyle
            : new RegionStyle
            {
                FillHex = _project.DefaultFillHex,
                StrokeHex = _project.DefaultStrokeHex,
                StrokeThickness = _project.DefaultStrokeThickness,
                Opacity = 1.0
            };

        RegionFillTextBox.Text = style.FillHex;
        RegionStrokeTextBox.Text = style.StrokeHex;
        RegionStrokeWidthTextBox.Text = style.StrokeThickness.ToString("0.###", CultureInfo.InvariantCulture);
        RegionOpacityTextBox.Text = style.Opacity.ToString("0.###", CultureInfo.InvariantCulture);
        RegionNoteTextBox.Text = style.Note ?? string.Empty;
        RegionLegendComboBox.SelectedItem = _project.Legend.Items.FirstOrDefault(item => item.Id == style.LegendItemId);

        if (_project is not null && _document is not null)
        {
            MapCanvasView.ApplyProject(_project, region.Key);
        }
    }

    private bool TryApplyProjectMetadata(out string errorMessage)
    {
        errorMessage = string.Empty;

        if (_project is null)
        {
            errorMessage = "No project is currently loaded.";
            return false;
        }

        if (!TryNormalizeColor(BackgroundHexTextBox.Text, "Background", out var backgroundHex, out errorMessage) ||
            !TryNormalizeColor(DefaultFillTextBox.Text, "Default fill", out var defaultFillHex, out errorMessage) ||
            !TryNormalizeColor(DefaultStrokeTextBox.Text, "Default stroke", out var defaultStrokeHex, out errorMessage))
        {
            return false;
        }

        _project.ProjectName = string.IsNullOrWhiteSpace(ProjectNameTextBox.Text) ? "Untitled Project" : ProjectNameTextBox.Text.Trim();
        _project.BackgroundHex = backgroundHex;
        _project.DefaultFillHex = defaultFillHex;
        _project.DefaultStrokeHex = defaultStrokeHex;
        _project.Legend.Title = string.IsNullOrWhiteSpace(LegendTitleTextBox.Text) ? "Legend" : LegendTitleTextBox.Text.Trim();
        _project.Legend.IsVisible = LegendVisibleCheckBox.IsChecked != false;
        _project.Legend.Placement = (LegendPlacement?)LegendPlacementComboBox.SelectedItem ?? LegendPlacement.BottomLeft;

        return true;
    }

    private bool TryApplySelectedRegion(out MapRegionDefinition? region, out string errorMessage)
    {
        region = null;
        errorMessage = string.Empty;

        if (_project is null)
        {
            errorMessage = "No project is currently loaded.";
            return false;
        }

        region = RegionsListBox.SelectedItem as MapRegionDefinition;
        if (region is null)
        {
            errorMessage = "Select a region before applying changes.";
            return false;
        }

        if (!TryNormalizeColor(RegionFillTextBox.Text, "Region fill", out var fillHex, out errorMessage) ||
            !TryNormalizeColor(RegionStrokeTextBox.Text, "Region stroke", out var strokeHex, out errorMessage) ||
            !TryParseNumber(RegionStrokeWidthTextBox.Text, "Stroke width", 0, 10, out var strokeWidth, out errorMessage) ||
            !TryParseNumber(RegionOpacityTextBox.Text, "Opacity", 0, 1, out var opacity, out errorMessage))
        {
            return false;
        }

        var style = new RegionStyle
        {
            FillHex = fillHex,
            StrokeHex = strokeHex,
            StrokeThickness = strokeWidth,
            Opacity = opacity,
            LegendItemId = (RegionLegendComboBox.SelectedItem as LegendItem)?.Id,
            Note = string.IsNullOrWhiteSpace(RegionNoteTextBox.Text) ? null : RegionNoteTextBox.Text.Trim()
        };

        _project.RegionStyles[region.Key] = style;
        TouchProject($"Updated {region.DisplayName}.");
        MapCanvasView.ApplyProject(_project, region.Key);
        return true;
    }

    private bool TryCreateLegendDraft(out string label, out string colorHex, out string description, out string errorMessage)
    {
        label = string.Empty;
        colorHex = string.Empty;
        description = string.Empty;
        errorMessage = string.Empty;

        if (!TryNormalizeColor(LegendItemColorTextBox.Text, "Legend color", out colorHex, out errorMessage))
        {
            return false;
        }

        label = string.IsNullOrWhiteSpace(LegendItemLabelTextBox.Text) ? "Category" : LegendItemLabelTextBox.Text.Trim();
        description = LegendItemDescriptionTextBox.Text?.Trim() ?? string.Empty;
        return true;
    }

    private static bool TryNormalizeColor(string? value, string fieldName, out string normalizedHex, out string errorMessage)
    {
        normalizedHex = string.Empty;
        errorMessage = string.Empty;

        if (string.IsNullOrWhiteSpace(value))
        {
            errorMessage = $"{fieldName} is required.";
            return false;
        }

        try
        {
            normalizedHex = ColorScale.NormalizeHex(value);
            return true;
        }
        catch
        {
            errorMessage = $"{fieldName} must be a valid hex color such as #FF0000.";
            return false;
        }
    }

    private static bool TryParseNumber(string? value, string fieldName, double minimum, double maximum, out double parsedValue, out string errorMessage)
    {
        parsedValue = 0;
        errorMessage = string.Empty;

        if (string.IsNullOrWhiteSpace(value))
        {
            errorMessage = $"{fieldName} is required.";
            return false;
        }

        if (!double.TryParse(value, NumberStyles.Float, CultureInfo.InvariantCulture, out parsedValue))
        {
            errorMessage = $"{fieldName} must be a valid number.";
            return false;
        }

        if (parsedValue < minimum || parsedValue > maximum)
        {
            errorMessage = $"{fieldName} must be between {minimum.ToString("0.###", CultureInfo.InvariantCulture)} and {maximum.ToString("0.###", CultureInfo.InvariantCulture)}.";
            return false;
        }

        return true;
    }

    private void ShowValidationError(string title, string message)
    {
        System.Windows.MessageBox.Show(this, message, title, MessageBoxButton.OK, MessageBoxImage.Warning);
    }

    private void ColorTextBox_OnGotFocus(object sender, RoutedEventArgs e)
    {
        if (sender is not TextBox textBox)
        {
            return;
        }

        var friendlyName = textBox.Name switch
        {
            nameof(BackgroundHexTextBox) => "Background",
            nameof(DefaultFillTextBox) => "Default fill",
            nameof(DefaultStrokeTextBox) => "Default stroke",
            nameof(RegionFillTextBox) => "Region fill",
            nameof(RegionStrokeTextBox) => "Region stroke",
            nameof(LegendItemColorTextBox) => "Legend color",
            _ => "Custom color"
        };

        SetActiveColorTarget(textBox, friendlyName);
    }

    private void PaletteColorButton_OnClick(object sender, RoutedEventArgs e)
    {
        if (_activeColorTextBox is null)
        {
            ShowValidationError("Color Palette", "Click into a color field first, then choose a palette swatch.");
            return;
        }

        if (sender is Button button && button.Tag is string hex)
        {
            _activeColorTextBox.Text = hex;
            _activeColorTextBox.Focus();
        }
    }

    private void OpenColorWheelButton_OnClick(object sender, RoutedEventArgs e)
    {
        if (_activeColorTextBox is null)
        {
            ShowValidationError("Color Wheel", "Click into a color field first, then open the color wheel.");
            return;
        }

        PickColorIntoTextBox(_activeColorTextBox);
        _activeColorTextBox.Focus();
    }

    private void ClearActiveColorTargetButton_OnClick(object sender, RoutedEventArgs e)
    {
        _activeColorTextBox = null;
        ActiveColorFieldTextBlock.Text = "Active field: none";
    }

    private void SetActiveColorTarget(TextBox? textBox, string friendlyName)
    {
        _activeColorTextBox = textBox;
        ActiveColorFieldTextBlock.Text = $"Active field: {friendlyName}";
    }

    private void ApplyProjectSettingsButton_OnClick(object sender, RoutedEventArgs e)
    {
        if (_project is null)
        {
            return;
        }

        try
        {
            if (!TryApplyProjectMetadata(out var errorMessage))
            {
                ShowValidationError("Project Settings", errorMessage);
                return;
            }

            LoadSelectedRegionEditor(RegionsListBox.SelectedItem as MapRegionDefinition);
            MapCanvasView.ApplyProject(_project, GetSelectedRegionKey());
            TouchProject("Updated project settings.");
        }
        catch (Exception exception)
        {
            System.Windows.MessageBox.Show(this, exception.Message, "Project Settings", MessageBoxButton.OK, MessageBoxImage.Error);
        }
    }

    private void ApplyLegendSettingsButton_OnClick(object sender, RoutedEventArgs e)
    {
        if (_project is null)
        {
            return;
        }

        try
        {
            if (!TryApplyProjectMetadata(out var errorMessage))
            {
                ShowValidationError("Legend Settings", errorMessage);
                return;
            }

            MapCanvasView.ApplyProject(_project, GetSelectedRegionKey());
            TouchProject("Updated legend settings.");
        }
        catch (Exception exception)
        {
            System.Windows.MessageBox.Show(this, exception.Message, "Legend Settings", MessageBoxButton.OK, MessageBoxImage.Error);
        }
    }

    private void TouchProject(string status)
    {
        if (_project is null)
        {
            return;
        }

        _project.ModifiedUtc = DateTimeOffset.UtcNow;
        _isDirty = true;
        UpdateWindowTitle();
        SetStatus(status);
    }

    private string? GetSelectedRegionKey()
    {
        return RegionsListBox.SelectedItem is MapRegionDefinition region ? region.Key : null;
    }

    private string GetBundledWorldMapPath()
    {
        var path = Path.GetFullPath(Path.Combine(AppContext.BaseDirectory, "world.svg"));
        if (!File.Exists(path))
        {
            throw new FileNotFoundException("The bundled world.svg asset could not be found.", path);
        }

        return path;
    }

    private void SetStatus(string message)
    {
        StatusTextBlock.Text = message;
    }

    private void UpdateWindowTitle()
    {
        var name = _project?.ProjectName ?? "MapEngine";
        Title = _isDirty ? $"MapEngine - {name} *" : $"MapEngine - {name}";
    }

    private void MapCanvasView_OnRegionSelected(object? sender, string regionKey)
    {
        var region = _allRegions.FirstOrDefault(item => item.Key.Equals(regionKey, StringComparison.OrdinalIgnoreCase));
        if (region is null)
        {
            return;
        }

        RegionsListBox.SelectedItem = region;
    }

    private void RegionsListBox_OnSelectionChanged(object sender, System.Windows.Controls.SelectionChangedEventArgs e)
    {
        if (_suppressUiUpdates)
        {
            return;
        }

        LoadSelectedRegionEditor(RegionsListBox.SelectedItem as MapRegionDefinition);
    }

    private void RegionSearchTextBox_OnTextChanged(object sender, System.Windows.Controls.TextChangedEventArgs e)
    {
        RefreshRegionList();
    }

    private void LegendItemsListBox_OnSelectionChanged(object sender, System.Windows.Controls.SelectionChangedEventArgs e)
    {
        if (LegendItemsListBox.SelectedItem is not LegendItem item)
        {
            LegendItemLabelTextBox.Text = string.Empty;
            LegendItemColorTextBox.Text = "#4F81BD";
            LegendItemDescriptionTextBox.Text = string.Empty;
            return;
        }

        LegendItemLabelTextBox.Text = item.Label;
        LegendItemColorTextBox.Text = item.ColorHex;
        LegendItemDescriptionTextBox.Text = item.Description;
    }

    private void NewProjectButton_OnClick(object sender, RoutedEventArgs e)
    {
        try
        {
            CreateNewProject();
        }
        catch (Exception exception)
        {
            System.Windows.MessageBox.Show(this, exception.Message, "MapEngine", MessageBoxButton.OK, MessageBoxImage.Error);
        }
    }

    private void OpenProjectButton_OnClick(object sender, RoutedEventArgs e)
    {
        var dialog = new Microsoft.Win32.OpenFileDialog
        {
            Filter = "MapEngine Project (*.mapengine.json)|*.mapengine.json|JSON files (*.json)|*.json|All files (*.*)|*.*"
        };

        if (dialog.ShowDialog(this) != true)
        {
            return;
        }

        try
        {
            LoadProject(dialog.FileName);
        }
        catch (Exception exception)
        {
            System.Windows.MessageBox.Show(this, exception.Message, "Open Project", MessageBoxButton.OK, MessageBoxImage.Error);
        }
    }

    private void SaveProjectButton_OnClick(object sender, RoutedEventArgs e)
    {
        SaveProject(saveAs: false);
    }

    private void SaveProjectAsButton_OnClick(object sender, RoutedEventArgs e)
    {
        SaveProject(saveAs: true);
    }

    private void SaveProject(bool saveAs)
    {
        if (_project is null)
        {
            return;
        }

        try
        {
            if (!TryApplyProjectMetadata(out var errorMessage))
            {
                ShowValidationError("Save Project", errorMessage);
                return;
            }

            var path = _project.ProjectFilePath;

            if (saveAs || string.IsNullOrWhiteSpace(path))
            {
                var dialog = new Microsoft.Win32.SaveFileDialog
                {
                    Filter = "MapEngine Project (*.mapengine.json)|*.mapengine.json|JSON files (*.json)|*.json",
                    FileName = $"{_project.ProjectName}.mapengine.json"
                };

                if (dialog.ShowDialog(this) != true)
                {
                    return;
                }

                path = dialog.FileName;
            }

            _projectFileService.Save(_project, path!);
            _isDirty = false;
            UpdateWindowTitle();
            SetStatus($"Saved project to '{path}'.");
        }
        catch (Exception exception)
        {
            System.Windows.MessageBox.Show(this, exception.Message, "Save Project", MessageBoxButton.OK, MessageBoxImage.Error);
        }
    }

    private void ImportCsvButton_OnClick(object sender, RoutedEventArgs e)
    {
        if (_project is null || _document is null)
        {
            return;
        }

        var dialog = new Microsoft.Win32.OpenFileDialog
        {
            Filter = "CSV files (*.csv)|*.csv|All files (*.*)|*.*"
        };

        if (dialog.ShowDialog(this) != true)
        {
            return;
        }

        try
        {
            var headers = _csvImportService.ReadHeaders(dialog.FileName);
            if (headers.Count == 0)
            {
                ShowValidationError("Import CSV", "The selected CSV file does not contain a header row.");
                return;
            }

            var configurationWindow = new CsvImportWindow(dialog.FileName, headers)
            {
                Owner = this
            };

            if (configurationWindow.ShowDialog() != true || configurationWindow.ImportRequest is null)
            {
                return;
            }

            if (!TryApplyProjectMetadata(out var errorMessage))
            {
                ShowValidationError("Import CSV", errorMessage);
                return;
            }

            var result = _csvImportService.Import(_document, _project, configurationWindow.ImportRequest);
            foreach (var pair in result.ImportedStyles)
            {
                _project.RegionStyles[pair.Key] = pair.Value;
            }

            if (result.GeneratedLegend is not null)
            {
                _project.Legend = result.GeneratedLegend;
                RefreshLegendBindings();
                LegendVisibleCheckBox.IsChecked = _project.Legend.IsVisible;
                LegendTitleTextBox.Text = _project.Legend.Title;
                LegendPlacementComboBox.SelectedItem = _project.Legend.Placement;
            }

            TouchProject($"Imported CSV. Matched {result.MatchedRegions} regions.");
            LoadSelectedRegionEditor(RegionsListBox.SelectedItem as MapRegionDefinition);
            MapCanvasView.ApplyProject(_project, GetSelectedRegionKey());
        }
        catch (Exception exception)
        {
            System.Windows.MessageBox.Show(this, exception.Message, "Import CSV", MessageBoxButton.OK, MessageBoxImage.Error);
        }
    }

    private void ExportSvgButton_OnClick(object sender, RoutedEventArgs e)
    {
        if (_project is null || _document is null)
        {
            return;
        }

        var dialog = new Microsoft.Win32.SaveFileDialog
        {
            Filter = "Scalable Vector Graphic (*.svg)|*.svg",
            FileName = $"{_project.ProjectName}.svg"
        };

        if (dialog.ShowDialog(this) != true)
        {
            return;
        }

        try
        {
            if (!TryApplyProjectMetadata(out var errorMessage))
            {
                ShowValidationError("Export SVG", errorMessage);
                return;
            }

            if (RegionsListBox.SelectedItem is MapRegionDefinition)
            {
                if (!TryApplySelectedRegion(out _, out errorMessage))
                {
                    ShowValidationError("Export SVG", errorMessage);
                    return;
                }
            }

            _svgExportService.Export(_document, _project, dialog.FileName);
            SetStatus($"Exported SVG to '{dialog.FileName}'.");
        }
        catch (Exception exception)
        {
            System.Windows.MessageBox.Show(this, exception.Message, "Export SVG", MessageBoxButton.OK, MessageBoxImage.Error);
        }
    }

    private void ExportPngButton_OnClick(object sender, RoutedEventArgs e)
    {
        if (_project is null)
        {
            return;
        }

        var dialog = new Microsoft.Win32.SaveFileDialog
        {
            Filter = "PNG image (*.png)|*.png",
            FileName = $"{_project.ProjectName}.png"
        };

        if (dialog.ShowDialog(this) != true)
        {
            return;
        }

        try
        {
            if (!TryApplyProjectMetadata(out var errorMessage))
            {
                ShowValidationError("Export PNG", errorMessage);
                return;
            }

            if (RegionsListBox.SelectedItem is MapRegionDefinition)
            {
                if (!TryApplySelectedRegion(out _, out errorMessage))
                {
                    ShowValidationError("Export PNG", errorMessage);
                    return;
                }
            }

            MapCanvasView.ApplyProject(_project, GetSelectedRegionKey());
            MapCanvasView.ExportToPng(dialog.FileName);
            SetStatus($"Exported PNG to '{dialog.FileName}'.");
        }
        catch (Exception exception)
        {
            System.Windows.MessageBox.Show(this, exception.Message, "Export PNG", MessageBoxButton.OK, MessageBoxImage.Error);
        }
    }

    private void ApplyRegionButton_OnClick(object sender, RoutedEventArgs e)
    {
        try
        {
            if (!TryApplyProjectMetadata(out var errorMessage))
            {
                ShowValidationError("Apply Region", errorMessage);
                return;
            }

            if (!TryApplySelectedRegion(out _, out errorMessage))
            {
                ShowValidationError("Apply Region", errorMessage);
            }
        }
        catch (Exception exception)
        {
            System.Windows.MessageBox.Show(this, exception.Message, "Apply Region", MessageBoxButton.OK, MessageBoxImage.Error);
        }
    }

    private void UseLegendColorButton_OnClick(object sender, RoutedEventArgs e)
    {
        if (RegionLegendComboBox.SelectedItem is LegendItem item)
        {
            RegionFillTextBox.Text = item.ColorHex;
            return;
        }

        ShowValidationError("Legend Item", "Choose a legend item before copying its color.");
    }

    private void ResetRegionButton_OnClick(object sender, RoutedEventArgs e)
    {
        if (_project is null)
        {
            return;
        }

        if (RegionsListBox.SelectedItem is not MapRegionDefinition region)
        {
            ShowValidationError("Reset Region", "Select a region before resetting it.");
            return;
        }

        _project.RegionStyles.Remove(region.Key);
        LoadSelectedRegionEditor(region);
        TouchProject($"Reset {region.DisplayName} to the project defaults.");
        MapCanvasView.ApplyProject(_project, region.Key);
    }

    private void AddLegendItemButton_OnClick(object sender, RoutedEventArgs e)
    {
        if (_project is null)
        {
            return;
        }

        try
        {
            if (!TryApplyProjectMetadata(out var errorMessage))
            {
                ShowValidationError("Add Legend Item", errorMessage);
                return;
            }

            if (!TryCreateLegendDraft(out var label, out var colorHex, out var description, out errorMessage))
            {
                ShowValidationError("Add Legend Item", errorMessage);
                return;
            }

            var item = new LegendItem
            {
                Label = label,
                ColorHex = colorHex,
                Description = description
            };

            _project.Legend.Items.Add(item);
            RefreshLegendBindings();
            LegendItemsListBox.SelectedItem = item;
            TouchProject("Added a legend item.");
            MapCanvasView.ApplyProject(_project, GetSelectedRegionKey());
        }
        catch (Exception exception)
        {
            System.Windows.MessageBox.Show(this, exception.Message, "Add Legend Item", MessageBoxButton.OK, MessageBoxImage.Error);
        }
    }

    private void UpdateLegendItemButton_OnClick(object sender, RoutedEventArgs e)
    {
        if (_project is null)
        {
            return;
        }

        if (LegendItemsListBox.SelectedItem is not LegendItem item)
        {
            ShowValidationError("Update Legend Item", "Select a legend item before updating it.");
            return;
        }

        try
        {
            if (!TryApplyProjectMetadata(out var errorMessage))
            {
                ShowValidationError("Update Legend Item", errorMessage);
                return;
            }

            if (!TryCreateLegendDraft(out var label, out var colorHex, out var description, out errorMessage))
            {
                ShowValidationError("Update Legend Item", errorMessage);
                return;
            }

            item.Label = label;
            item.ColorHex = colorHex;
            item.Description = description;

            RefreshLegendBindings();
            LegendItemsListBox.SelectedItem = _project.Legend.Items.FirstOrDefault(candidate => candidate.Id == item.Id);
            TouchProject("Updated the legend item.");
            MapCanvasView.ApplyProject(_project, GetSelectedRegionKey());
        }
        catch (Exception exception)
        {
            System.Windows.MessageBox.Show(this, exception.Message, "Update Legend Item", MessageBoxButton.OK, MessageBoxImage.Error);
        }
    }

    private void RemoveLegendItemButton_OnClick(object sender, RoutedEventArgs e)
    {
        if (_project is null)
        {
            return;
        }

        if (LegendItemsListBox.SelectedItem is not LegendItem item)
        {
            ShowValidationError("Remove Legend Item", "Select a legend item before removing it.");
            return;
        }

        _project.Legend.Items.Remove(item);
        foreach (var style in _project.RegionStyles.Values.Where(style => style.LegendItemId == item.Id))
        {
            style.LegendItemId = null;
        }

        RefreshLegendBindings();
        LegendItemLabelTextBox.Text = string.Empty;
        LegendItemColorTextBox.Text = "#4F81BD";
        LegendItemDescriptionTextBox.Text = string.Empty;
        TouchProject("Removed the legend item.");
        MapCanvasView.ApplyProject(_project, GetSelectedRegionKey());
    }

    private void PickBackgroundColorButton_OnClick(object sender, RoutedEventArgs e)
    {
        PickColorIntoTextBox(BackgroundHexTextBox);
    }

    private void PickDefaultFillColorButton_OnClick(object sender, RoutedEventArgs e)
    {
        PickColorIntoTextBox(DefaultFillTextBox);
    }

    private void PickDefaultStrokeColorButton_OnClick(object sender, RoutedEventArgs e)
    {
        PickColorIntoTextBox(DefaultStrokeTextBox);
    }

    private void PickRegionFillColorButton_OnClick(object sender, RoutedEventArgs e)
    {
        PickColorIntoTextBox(RegionFillTextBox);
    }

    private void PickRegionStrokeColorButton_OnClick(object sender, RoutedEventArgs e)
    {
        PickColorIntoTextBox(RegionStrokeTextBox);
    }

    private void PickLegendColorButton_OnClick(object sender, RoutedEventArgs e)
    {
        PickColorIntoTextBox(LegendItemColorTextBox);
    }

    private static void PickColorIntoTextBox(System.Windows.Controls.TextBox textBox)
    {
        using var dialog = new Forms.ColorDialog();
        try
        {
            dialog.Color = System.Drawing.ColorTranslator.FromHtml(ColorScale.NormalizeHex(textBox.Text));
        }
        catch
        {
            dialog.Color = System.Drawing.Color.LightGray;
        }

        if (dialog.ShowDialog() == Forms.DialogResult.OK)
        {
            textBox.Text = $"#{dialog.Color.R:X2}{dialog.Color.G:X2}{dialog.Color.B:X2}";
        }
    }
}
